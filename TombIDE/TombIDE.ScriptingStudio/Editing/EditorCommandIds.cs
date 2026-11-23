namespace TombIDE.ScriptingStudio.Editing;

/// <summary>
/// The ids of the editor commands of the quality-of-life slice (owner feedback 2): the indentation commands, the line commands, the toggles of the view and the
/// bracket command. The core commands are <see cref="TombIDE.ScriptingStudio.Commands.StudioCommandIds"/>.
/// </summary>
public static class EditorCommandIds
{
	/// <summary>Makes the Tab key insert spaces, and leaves the text alone.</summary>
	public const string DocumentIndentUsingSpaces = "document.indentUsingSpaces";

	/// <summary>Makes the Tab key insert a tab character, and leaves the text alone.</summary>
	public const string DocumentIndentUsingTabs = "document.indentUsingTabs";

	/// <summary>Opens the list of tab sizes (1 to 8) of the active editor.</summary>
	public const string DocumentChangeTabSize = "document.changeTabSize";

	/// <summary>Reads the indentation from the text of the active document.</summary>
	public const string DocumentDetectIndentation = "document.detectIndentation";

	/// <summary>Converts the leading tabs of the active document to spaces.</summary>
	public const string DocumentConvertIndentationToSpaces = "document.convertIndentationToSpaces";

	/// <summary>Converts the leading spaces of the active document to tabs.</summary>
	public const string DocumentConvertIndentationToTabs = "document.convertIndentationToTabs";

	/// <summary>Moves the caret to the bracket that matches the one it touches.</summary>
	public const string EditGoToBracket = "edit.goToBracket";
}
