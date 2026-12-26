namespace TombIDE.ScriptingStudio.Documents.ViewSwitch;

/// <summary>
/// The view of a file that a <see cref="ViewSwitchButton"/> takes the user to.
/// </summary>
internal enum EditorViewKind
{
	/// <summary>
	/// The text editor of the file ("View Code").
	/// </summary>
	Code,

	/// <summary>
	/// The designer of the file ("View Designer").
	/// </summary>
	Designer
}
