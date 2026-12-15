using Nickelony.Toolkit.Localization;
using System;
using TombIDE.Core.Game;
using TombIDE.Core.Projects;

namespace TombIDE.Presentation.Rename;

/// <summary>
/// The Rename Launcher dialog (design U06): the shared rename dialog with <c>.exe</c> after the box, the help line that turns into the error line, and the change that the rename makes. OK is
/// disabled while the name is empty, is the name that the launcher has, is taken by another file of the project folder, is the name of the engine's own program, or is not a name that Windows
/// lets a file have. The characters that a file name cannot hold are left out.
/// </summary>
public sealed class LauncherRenameDialogViewModel : RenameDialogViewModel
{
	private readonly Localizer _text;
	private readonly ILauncherRenamer _renamer;
	private readonly Func<Project> _project;
	private readonly string _currentFileName;
	private readonly RenameLineViewModel _line;

	/// <summary>
	/// Creates the dialog.
	/// </summary>
	/// <param name="text">The texts.</param>
	/// <param name="renamer">Checks the name.</param>
	/// <param name="currentProject">Gives the project as it is now.</param>
	/// <param name="currentName">The name that the launcher has, without <c>.exe</c>.</param>
	public LauncherRenameDialogViewModel(Localizer text, ILauncherRenamer renamer, Func<Project> currentProject, string currentName)
		: base(text, text["TombIDE.Shell.Rename.Launcher.Title"], currentName, text["TombIDE.Shell.Rename.Launcher.Help"])
	{
		_text = text;
		_renamer = renamer;
		_project = currentProject;
		_currentFileName = currentName + ".exe";

		NameSuffix = ".exe";

		var section = new RenameSectionViewModel(text["TombIDE.Shell.Rename.Launcher.Section"]);

		_line = section.Add(new RenameLineViewModel(string.Empty, text["TombIDE.Shell.Rename.Launcher.Note"]));

		AddSection(section);
		Revalidate();
	}

	/// <inheritdoc/>
	protected override bool HasChanges
		=> _renamer.Check(_project(), TrimmedName).Status == LauncherNameStatus.Ok;

	/// <inheritdoc/>
	protected override string? ValidateName(string name)
	{
		LauncherNameCheck check = _renamer.Check(_project(), name);

		return check.Status switch
		{
			LauncherNameStatus.Ok => null,
			LauncherNameStatus.Empty => _text["TombIDE.Shell.Rename.Launcher.ErrorEmpty"],
			// The name that the launcher has is not an error: the dialog only has nothing to do (OK stays disabled).
			LauncherNameStatus.Unchanged => null,
			LauncherNameStatus.Taken => _text.Format("TombIDE.Shell.Rename.Launcher.ErrorTaken", check.FileName),
			LauncherNameStatus.EngineExecutable => _text.Format("TombIDE.Shell.Rename.Launcher.ErrorEngine", check.FileName),
			LauncherNameStatus.NoLauncher => _text["TombIDE.Shell.Rename.Launcher.ErrorNoLauncher"],
			_ => _text.Format("TombIDE.Shell.Rename.Launcher.ErrorInvalid", check.FileName)
		};
	}

	/// <inheritdoc/>
	protected override void Refresh(string name, bool isValid)
	{
		LauncherNameCheck check = _renamer.Check(_project(), name);
		string shown = check.Name.Length > 0 ? check.FileName : _currentFileName;

		_line.Text = _text.Format("TombIDE.Shell.Rename.Launcher.Line", _currentFileName, shown);
	}
}
