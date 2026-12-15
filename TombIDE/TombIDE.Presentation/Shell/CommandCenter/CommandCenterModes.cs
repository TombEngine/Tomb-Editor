namespace TombIDE.Presentation.Shell.CommandCenter;

/// <summary>
/// The prefixes of the modes of the Command Center, which the user types first to pick a mode (design V23, V24). The shell owns <c>&gt;</c>, <c>project </c>, <c>page </c> and <c>file </c> and the
/// empty prefix; the Scripting Studio of the project in front adds its own (<c>@</c>, <c>@:</c>, <c>:</c>, <c>#</c>, <c>edt </c>, <c>%</c>, <c>tab </c>) as the same prefixes that VS Code uses. The quick pick
/// library reserves <c>?</c> for the list of modes.
/// </summary>
public static class CommandCenterModes
{
	/// <summary>The mode that has no prefix. It follows the page: on the Script page it lists the files of the project (the mode of the studio), on every other page the pages of the project.</summary>
	public const string GoTo = "";

	/// <summary>The mode that lists every command of the shell and of the studio with its shortcut.</summary>
	public const string Commands = ">";

	/// <summary>The mode that searches the open and recent projects, and opens or switches to the one that is chosen. It left <c>#</c>, which is the symbols of the project, as in VS Code.</summary>
	public const string Projects = "project ";

	/// <summary>The mode that lists the pages of the project in front; it is the empty prefix on every page except the Script page, and this prefix keeps it reachable from there.</summary>
	public const string Pages = "page ";

	/// <summary>The mode that lists the files of the studio when the Script page is not in front, where the empty prefix lists the pages.</summary>
	public const string Files = "file ";
}
