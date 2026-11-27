namespace TombIDE.Presentation.Shell.CommandCenter;

/// <summary>
/// The prefixes of the modes of the Command Center, which the user types first to pick a mode (design V23, V24): nothing for the first mode, <c>&gt;</c> for the commands, <c>#</c> for the
/// projects. The quick pick library reserves <c>?</c> for the list of modes.
/// </summary>
public static class CommandCenterModes
{
	/// <summary>The first mode, which has no prefix: go to a page of the project in front.</summary>
	public const string GoTo = "";

	/// <summary>The mode that lists every command of the shell with its shortcut.</summary>
	public const string Commands = ">";

	/// <summary>The mode that searches the open and recent projects, and opens or switches to the one that is chosen.</summary>
	public const string Projects = "#";
}
