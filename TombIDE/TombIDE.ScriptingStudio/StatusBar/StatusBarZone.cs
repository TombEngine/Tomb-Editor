namespace TombIDE.ScriptingStudio.StatusBar;

/// <summary>
/// The three zones of the status bar (plan phase 5): the position and counts on the left, the argument hint box in the center, and the state
/// of the build, the servers and the encoding with the zoom on the right.
/// </summary>
public enum StatusBarZone
{
	/// <summary>Row and column, the selection, the error and warning counts.</summary>
	Left,

	/// <summary>The argument hint box (T10).</summary>
	Center,

	/// <summary>The build state, the server state, the encoding item and the zoom.</summary>
	Right
}
