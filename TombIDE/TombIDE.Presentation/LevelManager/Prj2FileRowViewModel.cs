using CommunityToolkit.Mvvm.ComponentModel;

namespace TombIDE.Presentation.LevelManager;

/// <summary>
/// A <c>.prj2</c> file of the selected level in the grid of the Settings tab (design V10): its name and when it was changed, with the mark of a backup of the level editor.
/// </summary>
public sealed class Prj2FileRowViewModel : ObservableObject
{
	/// <summary>
	/// Creates the row.
	/// </summary>
	/// <param name="name">The name of the file, with its extension.</param>
	/// <param name="modifiedText">When the file was changed, as the grid shows it ("Today 10:42").</param>
	/// <param name="isBackup">Whether the file is a backup of the level editor.</param>
	/// <param name="backupText">The text of the backup chip.</param>
	public Prj2FileRowViewModel(string name, string modifiedText, bool isBackup, string backupText)
	{
		Name = name;
		ModifiedText = modifiedText;
		IsBackup = isBackup;
		BackupText = isBackup ? backupText : string.Empty;
	}

	/// <summary>Gets the name of the file, with its extension.</summary>
	public string Name { get; }

	/// <summary>Gets when the file was changed, as the grid shows it.</summary>
	public string ModifiedText { get; }

	/// <summary>Gets a value indicating whether the file is a backup of the level editor.</summary>
	public bool IsBackup { get; }

	/// <summary>Gets the text of the chip that marks a backup, or an empty text.</summary>
	public string BackupText { get; }
}
