using CommunityToolkit.Mvvm.ComponentModel;
using System.Windows.Input;

namespace TombIDE.Presentation.Game;

/// <summary>
/// Which folder of the project a row of the locations is about.
/// </summary>
public enum GameLocationKind
{
	/// <summary>The project folder.</summary>
	Project,

	/// <summary>The engine folder, which never changes.</summary>
	EngineFolder,

	/// <summary>The script folder.</summary>
	Script,

	/// <summary>The levels folder.</summary>
	Levels,

	/// <summary>The plugins folder of an engine that has plugins.</summary>
	Plugins
}

/// <summary>
/// One folder of the project as the Project section shows it (design U01): a label, the path as a read-only line (a path inside the project reads "Project folder\Levels" with the prefix muted;
/// a path outside it is shown in full), Open, and Change... where the engine allows it or the word "Fixed" where it keeps the folder.
/// </summary>
public sealed class LocationRowViewModel : ObservableObject
{
	/// <summary>
	/// Creates the row.
	/// </summary>
	/// <param name="kind">Which folder the row is about.</param>
	/// <param name="label">The label.</param>
	/// <param name="prefix">The muted start of a path inside the project ("Project folder\"), or an empty text.</param>
	/// <param name="path">The rest of the path.</param>
	/// <param name="fullPath">The full path, for the tooltip and Copy Full Path.</param>
	/// <param name="changeKind">What the row offers for changing the folder.</param>
	/// <param name="openCommand">Shows the folder in the file explorer.</param>
	/// <param name="changeCommand">Changes the folder; <see langword="null"/> for a row that cannot.</param>
	/// <param name="copyCommand">Copies the full path.</param>
	public LocationRowViewModel(
		GameLocationKind kind,
		string label,
		string prefix,
		string path,
		string fullPath,
		LocationChangeKind changeKind,
		ICommand openCommand,
		ICommand? changeCommand,
		ICommand copyCommand)
	{
		Kind = kind;
		Label = label;
		Prefix = prefix;
		Path = path;
		FullPath = fullPath;
		ChangeKind = changeKind;
		OpenCommand = openCommand;
		ChangeCommand = changeCommand;
		CopyCommand = copyCommand;
	}

	/// <summary>Gets which folder the row is about.</summary>
	public GameLocationKind Kind { get; }

	/// <summary>Gets the label, which the column of labels is as wide as the longest of.</summary>
	public string Label { get; }

	/// <summary>Gets the muted start of a path inside the project, or an empty text.</summary>
	public string Prefix { get; }

	/// <summary>Gets the path after the prefix.</summary>
	public string Path { get; }

	/// <summary>Gets the full path, which is the tooltip of the row.</summary>
	public string FullPath { get; }

	/// <summary>Gets what the row offers for changing the folder.</summary>
	public LocationChangeKind ChangeKind { get; }

	/// <summary>Gets a value indicating whether the row has Change....</summary>
	public bool CanChange => ChangeKind == LocationChangeKind.Changeable;

	/// <summary>Gets a value indicating whether the row says "Fixed": the engine keeps the folder where it is.</summary>
	public bool IsFixed => ChangeKind == LocationChangeKind.Fixed;

	/// <summary>Shows the folder in the file explorer.</summary>
	public ICommand OpenCommand { get; }

	/// <summary>Asks for another folder; <see langword="null"/> when the row cannot change.</summary>
	public ICommand? ChangeCommand { get; }

	/// <summary>Copies the full path to the clipboard.</summary>
	public ICommand CopyCommand { get; }
}

/// <summary>
/// What a location row offers for changing its folder.
/// </summary>
public enum LocationChangeKind
{
	/// <summary>Nothing: the folder is not one that the user changes (the project folder, the engine folder).</summary>
	None,

	/// <summary>The word "Fixed": the engine keeps the folder where it is.</summary>
	Fixed,

	/// <summary>Change....</summary>
	Changeable
}
