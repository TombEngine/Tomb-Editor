using Nickelony.Toolkit.Localization;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TombIDE.Core.Engines;
using TombIDE.Core.LevelManager;
using TombIDE.Core.Projects;

namespace TombIDE.Presentation.Rename;

/// <summary>
/// The Rename Level dialog (design R9, V15; plan step 6.4, [FLOW-RENAME-LEVEL]): the same dialog as Rename Project, with the sections of a level. "Files and folders" has the option to
/// rename the level folder as well (with the live path preview; an external level keeps its folder, and the dialog says why) and the <c>.prj2</c> and data file name, which a rename keeps.
/// "Script" has the option to rename the entries that the engine keeps for the level in the scripts; what those entries are is data of the engine
/// (<see cref="LevelDefaults.RenameEntries"/>), and an entry that the scripts lack disables the option with the reason under it.
/// </summary>
/// <remarks>
/// OK is disabled while the name is empty after the characters that a folder or a script cannot hold are removed, while another level has the name, while the folder option is on and a folder
/// of that name is there, and while nothing would change.
/// </remarks>
public sealed class LevelRenameDialogViewModel : RenameDialogViewModel
{
	private readonly Localizer _text;
	private readonly Project _project;
	private readonly ProjectLevel _level;
	private readonly LevelRenameChoices _initial;
	private readonly string _levelFolderName;
	private readonly RenameOptionViewModel _folderOption;
	private readonly RenameOptionViewModel? _scriptOption;

	/// <summary>
	/// Creates the dialog.
	/// </summary>
	/// <param name="text">The texts.</param>
	/// <param name="project">The project that lists the level.</param>
	/// <param name="level">The level that is renamed.</param>
	/// <param name="scriptStatus">What the scripts already say about the level, as the studio reports it.</param>
	public LevelRenameDialogViewModel(Localizer text, Project project, ProjectLevel level, LevelScriptStatus scriptStatus)
		: base(text, text["TombIDE.Shell.Rename.Level.Title"], level.Name, text["TombIDE.Shell.Rename.Level.Help"])
	{
		_text = text;
		_project = project;
		_level = level;
		_levelFolderName = Path.GetFileName(level.Directory);
		_initial = LevelRenamePlanner.Initial(project, level, scriptStatus);

		var files = new RenameSectionViewModel(text["TombIDE.Shell.Rename.Level.FilesSection"]);

		_folderOption = files.Add(new RenameOptionViewModel(text["TombIDE.Shell.Rename.Level.FolderOption"], isChecked: _initial.ShouldRenameFolder));

		if (!_initial.CanRenameFolder)
			_folderOption.UnavailableReason = text["TombIDE.Shell.Rename.Level.FolderExternal"];

		if (LevelFiles.ResolveMain(level) is { } file)
			_ = files.Add(new RenameLineViewModel(text.Format("TombIDE.Shell.Rename.Level.FileLine", Path.GetFileNameWithoutExtension(file)), text["TombIDE.Shell.Rename.Level.FileNote"]));

		AddSection(files);

		// An engine that keeps no entry for a level in its scripts has nothing to rename there.
		if (_initial.Entries != 0)
		{
			var script = new RenameSectionViewModel(text["TombIDE.Shell.Rename.Level.ScriptSection"]);

			_scriptOption = script.Add(new RenameOptionViewModel(text["TombIDE.Shell.Rename.Level.ScriptOption." + _initial.Entries], isChecked: _initial.ShouldRenameScript));

			if (!_initial.CanRenameScript)
				_scriptOption.UnavailableReason = DescribeMissingEntries();

			AddSection(script);
		}

		Revalidate();
	}

	/// <summary>Gets a value indicating whether the folder of the level is renamed after the name.</summary>
	public bool RenameFolder => _folderOption.IsChecked;

	/// <summary>Gets a value indicating whether the entries of the level in the scripts are renamed after the name.</summary>
	public bool RenameScriptEntries => _scriptOption?.IsChecked == true;

	/// <inheritdoc/>
	protected override bool HasChanges
	{
		get
		{
			string? name = LevelNames.ValidateName(TrimmedName);

			return name is not null && (name != _level.Name || (RenameFolder && !string.Equals(_levelFolderName, name, StringComparison.Ordinal)));
		}
	}

	/// <inheritdoc/>
	protected override string? ValidateName(string name)
	{
		string? cleaned = LevelNames.ValidateName(name);

		if (cleaned is null)
			return _text["TombIDE.Shell.Rename.Level.ErrorEmpty"];

		if (!string.Equals(cleaned, _level.Name, StringComparison.OrdinalIgnoreCase) && IsNameInUse(cleaned))
			return _text.Format("TombIDE.Shell.Rename.Level.ErrorNameInUse", cleaned);

		if (_folderOption.IsChecked)
		{
			string parent = Path.GetDirectoryName(_level.Directory) ?? string.Empty;
			string target = Path.Combine(parent, cleaned);

			// A folder that differs from the old one in case only is the old one: it is renamed, not refused.
			if (!string.Equals(cleaned, _levelFolderName, StringComparison.OrdinalIgnoreCase) && (Directory.Exists(target) || File.Exists(target)))
				return _text.Format("TombIDE.Shell.Rename.Level.ErrorFolderExists", cleaned, parent);
		}

		return null;
	}

	/// <inheritdoc/>
	protected override void Refresh(string name, bool isValid)
	{
		string shown = LevelNames.ValidateName(name) ?? _level.Name;
		string parent = Path.GetDirectoryName(_level.Directory) ?? string.Empty;
		string target = Path.Combine(parent, shown);

		_folderOption.Preview = string.Equals(shown, _levelFolderName, StringComparison.Ordinal)
			? _text.Format("TombIDE.Shell.Rename.Level.FolderKept", Display(_level.Directory))
			: _text.Format("TombIDE.Shell.Rename.Level.FolderPreview", Display(_level.Directory), Display(target));

		if (_scriptOption is not null)
			_scriptOption.Preview = DescribeScriptChange(shown);
	}

	private bool IsNameInUse(string name)
		=> _project.Document.Levels.Any(other => !string.Equals(other.Name, _level.Name, StringComparison.OrdinalIgnoreCase) && string.Equals(other.Name, name, StringComparison.OrdinalIgnoreCase));

	// The path as the dialog shows it: relative to the project folder for a level inside the project, the full path for any other.
	private string Display(string path)
	{
		string relative = Path.GetRelativePath(_project.Root, path);

		return relative.StartsWith("..", StringComparison.Ordinal) || Path.IsPathRooted(relative) ? path : relative;
	}

	private string DescribeScriptChange(string newName)
	{
		bool script = _initial.Entries.HasFlag(LevelRenameEntries.Script);
		bool language = _initial.Entries.HasFlag(LevelRenameEntries.Language);

		List<string> lines = [];

		if (script)
			lines.Add(_text.Format("TombIDE.Shell.Rename.Level.ScriptPreview", _level.Name, newName));

		if (language)
			lines.Add(_text.Format("TombIDE.Shell.Rename.Level.LanguagePreview", _level.Name, newName));

		return string.Join(Environment.NewLine, lines);
	}

	private string DescribeMissingEntries()
	{
		List<string> reasons = [];

		if (_initial.ShowScriptError)
			reasons.Add(_text.Format("TombIDE.Shell.Rename.Level.ScriptMissing", _level.Name));

		if (_initial.ShowLanguageError)
			reasons.Add(_text.Format("TombIDE.Shell.Rename.Level.LanguageMissing", _level.Name));

		return string.Join(Environment.NewLine, reasons);
	}
}
