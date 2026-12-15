using Nickelony.Toolkit.Localization;
using System;
using System.IO;
using TombIDE.Core.ProjectSetup;
using TombIDE.Core.Projects.Persistence;

namespace TombIDE.Presentation.Rename;

/// <summary>
/// The Rename Project dialog (design V06): the name, a muted line that becomes the error, and the section "Files and folders": the project file, which is always renamed with the project
/// (<c>Sunken Archive.trproj</c> to <c>Sunken Vault.trproj</c>), and the option to rename the project folder as well, with its live preview. Covers [FLOW-RENAME-PROJECT].
/// </summary>
/// <remarks>
/// OK is disabled while the name is empty, is <c>Engine</c> (the name of the folder inside a project), would give a project file that is there already, or, with the folder option on, would
/// give a folder that exists. The folder option is on when the project folder is named after the project now (the usual case), so that a project whose folder has another name does not
/// have its folder renamed by surprise.
/// </remarks>
public sealed class ProjectRenameDialogViewModel : RenameDialogViewModel
{
	private readonly Localizer _text;
	private readonly string _root;
	private readonly string _parent;
	private readonly string _currentFileName;
	private readonly string _currentFolderName;
	private readonly RenameLineViewModel _fileLine;
	private readonly RenameOptionViewModel _folderOption;

	/// <summary>
	/// Creates the dialog.
	/// </summary>
	/// <param name="text">The texts.</param>
	/// <param name="projectName">The current name of the project.</param>
	/// <param name="projectFile">The full path of the project file, whose folder is the project folder.</param>
	public ProjectRenameDialogViewModel(Localizer text, string projectName, string projectFile)
		: base(text, text["TombIDE.Shell.Rename.Project.Title"], projectName, text["TombIDE.Shell.Rename.Project.Help"])
	{
		_text = text;
		_root = Path.GetDirectoryName(Path.GetFullPath(projectFile)) ?? string.Empty;
		_parent = Path.GetDirectoryName(_root) ?? string.Empty;
		_currentFileName = Path.GetFileName(projectFile);
		_currentFolderName = Path.GetFileName(_root);

		var section = new RenameSectionViewModel(text["TombIDE.Shell.Rename.Project.Section"]);

		_fileLine = section.Add(new RenameLineViewModel(string.Empty, text["TombIDE.Shell.Rename.Project.FileNote"]));
		_folderOption = section.Add(new RenameOptionViewModel(text["TombIDE.Shell.Rename.Project.FolderOption"], isChecked: IsFolderInSync(projectName)));

		AddSection(section);
		Revalidate();
	}

	/// <summary>Gets a value indicating whether the project folder is renamed after the new name.</summary>
	public bool RenameFolder => _folderOption.IsChecked;

	/// <inheritdoc/>
	protected override bool HasChanges
		=> NameChanged || (RenameFolder && !string.Equals(FolderNameFor(TrimmedName), _currentFolderName, StringComparison.Ordinal));

	/// <inheritdoc/>
	protected override string? ValidateName(string name)
	{
		if (name.Length == 0)
			return _text["TombIDE.Shell.Rename.Project.ErrorEmpty"];

		if (ProjectNameRules.IsReserved(name))
			return _text.Format("TombIDE.Shell.Rename.Project.ErrorReserved", name);

		string newFileName = ProjectFileNames.FileNameFor(name);

		// A project file of that name in the folder would be replaced by this project and then lost; the file that this project has now is no obstacle (the name may change in case only).
		if (!string.Equals(newFileName, _currentFileName, StringComparison.OrdinalIgnoreCase) && File.Exists(Path.Combine(_root, newFileName)))
			return _text.Format("TombIDE.Shell.Rename.Project.ErrorFileExists", newFileName);

		if (_folderOption.IsChecked)
		{
			string folderName = FolderNameFor(name);
			string target = Path.Combine(_parent, folderName);

			// A folder that differs from the old one in case only is the old one: it is renamed, not refused.
			if (!string.Equals(folderName, _currentFolderName, StringComparison.OrdinalIgnoreCase) && (Directory.Exists(target) || File.Exists(target)))
				return _text.Format("TombIDE.Shell.Rename.Project.ErrorFolderExists", folderName, _parent);
		}

		return null;
	}

	/// <inheritdoc/>
	protected override void Refresh(string name, bool isValid)
	{
		string shownName = name.Length > 0 ? name : _currentFolderName;

		_fileLine.Text = _text.Format("TombIDE.Shell.Rename.Project.FileLine", _currentFileName, ProjectFileNames.FileNameFor(shownName));
		_folderOption.Preview = _text.Format("TombIDE.Shell.Rename.Project.FolderPreview", _root, Path.Combine(_parent, FolderNameFor(shownName)));
	}

	private bool IsFolderInSync(string projectName)
		=> string.Equals(_currentFolderName, FolderNameFor(projectName), StringComparison.OrdinalIgnoreCase);

	private static string FolderNameFor(string name)
		=> ProjectFileNames.Sanitize(name);
}
