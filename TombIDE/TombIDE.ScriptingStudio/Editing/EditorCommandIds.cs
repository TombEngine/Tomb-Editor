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

	/// <summary>Asks the language for the completions at the caret and opens the list, whatever was typed (Ctrl+Space).</summary>
	public const string EditTriggerCompletion = "edit.triggerCompletion";

	/// <summary>Copies the selected lines above themselves.</summary>
	public const string EditDuplicateLineUp = "edit.duplicateLineUp";

	/// <summary>Copies the selected lines below themselves.</summary>
	public const string EditDuplicateLineDown = "edit.duplicateLineDown";

	/// <summary>Moves the selected lines up by one line.</summary>
	public const string EditMoveLineUp = "edit.moveLineUp";

	/// <summary>Moves the selected lines down by one line.</summary>
	public const string EditMoveLineDown = "edit.moveLineDown";

	/// <summary>Deletes the selected lines.</summary>
	public const string EditDeleteLine = "edit.deleteLine";

	/// <summary>Starts a new line below the caret line.</summary>
	public const string EditInsertLineBelow = "edit.insertLineBelow";

	/// <summary>Starts a new line above the caret line.</summary>
	public const string EditInsertLineAbove = "edit.insertLineAbove";

	/// <summary>Joins the selected lines, or the caret line with the next one, into one line.</summary>
	public const string EditJoinLines = "edit.joinLines";

	/// <summary>Sorts the selected lines from A to Z.</summary>
	public const string EditSortLinesAscending = "edit.sortLinesAscending";

	/// <summary>Sorts the selected lines from Z to A.</summary>
	public const string EditSortLinesDescending = "edit.sortLinesDescending";

	/// <summary>Reverses the order of the selected lines.</summary>
	public const string EditReverseLines = "edit.reverseLines";

	/// <summary>Removes the lines that repeat an earlier selected line.</summary>
	public const string EditRemoveDuplicateLines = "edit.removeDuplicateLines";

	/// <summary>Changes the case of the selected text, or of the word at the caret.</summary>
	public const string EditToggleCase = "edit.toggleCase";

	/// <summary>Turns the wrapping of long lines on or off.</summary>
	public const string ViewToggleWordWrap = "view.toggleWordWrap";

	/// <summary>Draws or hides the dots of the spaces and the arrows of the tabs.</summary>
	public const string ViewToggleRenderWhitespace = "view.toggleRenderWhitespace";

	/// <summary>Draws or hides the indentation guides.</summary>
	public const string ViewToggleIndentationGuides = "view.toggleIndentationGuides";

	/// <summary>Shows or hides the scroll map beside the editor.</summary>
	public const string ViewToggleScrollMap = "view.toggleScrollMap";

	/// <summary>Shows or hides the minimap in front of the scroll map.</summary>
	public const string ViewToggleMinimap = "view.toggleMinimap";
}
