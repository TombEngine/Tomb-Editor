using Nickelony.CodeKit.Editor.LineEditing;
using Nickelony.CodeKit.Editor.Navigation;
using Nickelony.CodeKit.LanguageFeatures.DocumentColors;
using Nickelony.CodeKit.LanguageFeatures.Editing;
using Nickelony.CodeKit.LanguageFeatures.Formatting;
using Nickelony.CodeKit.LanguageFeatures.Navigation;
using Nickelony.CodeKit.LanguageFeatures.Rename;
using Nickelony.Toolkit.ColorSpaces;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace TombLib.Scripting.Editing;

/// <summary>
/// The operations of one script editor that the commands of the studio run: go to definition, format, comment out, toggle a
/// bookmark, zoom. The command handlers and view models of the studio hold this interface, never the control that implements it, so
/// a second host (an Avalonia editor) replaces only the control and not the commands (plan section 2.1).
/// </summary>
/// <remarks>
/// <para>
/// Every operation takes no editor-specific type: the arguments and results are the neutral types of the language features (a
/// <see cref="WorkspaceEdit"/>, a <see cref="DefinitionLocation"/>, a <see cref="FormattingOutcome"/>). An operation that needs the
/// user (a rename asks for a name, clearing the bookmarks asks to confirm) never opens a dialog; the caller asks and passes the
/// answer, or the host takes a callback in its services. An operation the language does not support does nothing and returns its
/// negative answer (<see langword="false"/>, an empty list, <see cref="FormattingOutcome.NothingToApply"/>).
/// </para>
/// <para>
/// The editor is an element of the UI thread of its host, so every member is called on that thread.
/// </para>
/// </remarks>
public interface IScriptEditorCommands
{
	/// <summary>
	/// Occurs when the zoom level of the editor changed (Ctrl and the mouse wheel, <see cref="ZoomIn"/>, <see cref="ZoomOut"/> or
	/// <see cref="ResetZoom"/>), for the zoom readout of the status bar.
	/// </summary>
	event EventHandler? ZoomChanged;

	/// <summary>
	/// Gets the zoom of the editor as a percentage of the font size of the settings; <c>100</c> when it is not zoomed.
	/// </summary>
	int ZoomLevel { get; }

	/// <summary>
	/// Gets the one-based numbers of the bookmarked lines, in ascending order.
	/// </summary>
	IReadOnlyList<int> BookmarkedLines { get; }

	/// <summary>
	/// Gets the one-based numbers of the lines that differ from the text of the file, in ascending order.
	/// </summary>
	IReadOnlyList<int> ChangedLines { get; }

	/// <summary>
	/// Asks the language for completions at the caret and shows the list (Ctrl+Space).
	/// </summary>
	/// <returns><see langword="true"/> when a list was shown.</returns>
	Task<bool> RequestCompletionAsync();

	/// <summary>
	/// Shows the hover at the caret with the diagnostic there, the keyboard way to what the pointer shows after a rest.
	/// </summary>
	/// <returns><see langword="true"/> when a hover or a diagnostic was shown.</returns>
	Task<bool> ShowHoverAsync();

	/// <summary>
	/// Asks the language for the signature of the call at the caret and shows it.
	/// </summary>
	/// <returns><see langword="true"/> when a signature was shown.</returns>
	Task<bool> RequestSignatureHelpAsync();

	/// <summary>
	/// Opens the code actions menu at the caret.
	/// </summary>
	/// <returns><see langword="true"/> when a menu was opened.</returns>
	Task<bool> OpenCodeActionsAsync();

	/// <summary>
	/// Moves to the definition of the name at the caret.
	/// </summary>
	/// <returns><see langword="true"/> when the caret or the application moved to a definition.</returns>
	Task<bool> GoToDefinitionAsync();

	/// <summary>
	/// Moves to the type definition of the name at the caret.
	/// </summary>
	/// <returns><see langword="true"/> when the caret or the application moved to a type definition.</returns>
	Task<bool> GoToTypeDefinitionAsync();

	/// <summary>
	/// Moves to the declaration of the name at the caret.
	/// </summary>
	/// <returns><see langword="true"/> when the caret or the application moved to a declaration.</returns>
	Task<bool> GoToDeclarationAsync();

	/// <summary>
	/// Finds the implementations of the name at the caret and moves to the one it names.
	/// </summary>
	/// <returns>The implementations that were found and whether the editor moved to the only one; the application shows the list when it did not.</returns>
	Task<ImplementationResult> GoToImplementationAsync();

	/// <summary>
	/// Finds every reference to the name at the caret, for the references pane of the application.
	/// </summary>
	/// <returns>The references; empty when the language has no reference provider.</returns>
	Task<IReadOnlyList<ReferenceLocation>> FindReferencesAsync();

	/// <summary>
	/// Opens the link under the caret, as a Ctrl+click on it does.
	/// </summary>
	/// <returns><see langword="true"/> when a link was under the caret and was opened.</returns>
	Task<bool> OpenLinkAtCaretAsync();

	/// <summary>
	/// Shows a place of this document: selects the range of the location, puts the caret on it and scrolls it into view.
	/// </summary>
	/// <param name="location">The place to show.</param>
	/// <param name="focus">Whether the editor takes the keyboard focus.</param>
	void ShowLocation(NavigationLocation location, bool focus = true);

	/// <summary>
	/// Grows the selection to the next larger syntactic range.
	/// </summary>
	/// <returns><see langword="true"/> when the selection grew.</returns>
	Task<bool> ExpandSelectionAsync();

	/// <summary>
	/// Shrinks the selection back to the range it had before the last expansion.
	/// </summary>
	/// <returns><see langword="true"/> when the selection shrank.</returns>
	bool ShrinkSelection();

	/// <summary>
	/// Asks whether the name at the caret can be renamed; the application then asks the user for the new name.
	/// </summary>
	/// <returns>The answer of the language; unsupported when the language cannot rename.</returns>
	Task<RenamePreparationResult> PrepareRenameAsync();

	/// <summary>
	/// Asks for the edits that rename the name at the caret; the application applies them to every document they name.
	/// </summary>
	/// <param name="newName">The new name.</param>
	/// <returns>How the request ended, with the edits when the language has them; unsupported when the language cannot rename.</returns>
	Task<RenameResult> GetRenameEditsAsync(string newName);

	/// <summary>
	/// Formats the whole document with the formatter of the language, in one undo step.
	/// </summary>
	/// <returns>What the formatter did.</returns>
	Task<FormattingOutcome> FormatDocumentAsync();

	/// <summary>
	/// Formats the selected text with the formatter of the language, in one undo step.
	/// </summary>
	/// <returns>What the formatter did.</returns>
	Task<FormattingOutcome> FormatSelectionAsync();

	/// <summary>
	/// Removes the whitespace at the end of every line of the document in one undo step.
	/// </summary>
	void TrimTrailingWhitespace();

	/// <summary>
	/// Finds the color whose text holds the caret.
	/// </summary>
	/// <returns>The color, or <see langword="null"/>.</returns>
	DocumentColor? FindColorAtCaret();

	/// <summary>
	/// Lists the ways to write a color as text.
	/// </summary>
	/// <param name="color">The color to write.</param>
	/// <param name="replacement">The color the user picked, or <see langword="null"/> to write the color as it is.</param>
	/// <param name="cancellationToken">A token that cancels the request.</param>
	/// <returns>The presentations; empty when the language cannot write the color.</returns>
	Task<IReadOnlyList<ColorPresentation>> GetColorPresentationsAsync(
		DocumentColor color,
		RgbColor? replacement = null,
		CancellationToken cancellationToken = default);

	/// <summary>
	/// Writes a presentation that <see cref="GetColorPresentationsAsync"/> returned into the document.
	/// </summary>
	/// <param name="presentation">The presentation to write.</param>
	/// <returns><see langword="true"/> when the text was changed.</returns>
	bool ApplyColorPresentation(ColorPresentation presentation);

	/// <summary>
	/// Puts a line comment at the indentation of each selected line, or on the caret line when nothing is selected; a line that is
	/// commented already is commented again and a blank line is left alone.
	/// </summary>
	void CommentLines();

	/// <summary>
	/// Removes one line comment from each selected line that starts with it, keeping its indentation; any other line is left alone.
	/// </summary>
	void UncommentLines();

	/// <summary>
	/// Comments out the selected lines at their smallest common indentation, or removes the line comment when every one of them has it.
	/// </summary>
	void ToggleLineComment();

	/// <summary>
	/// Wraps the selection in a block comment, or removes the block comment around it.
	/// </summary>
	void ToggleBlockComment();

	/// <summary>
	/// Applies a line operation (duplicate, move, join, delete, insert line, sort, change case, ...) to the selected lines.
	/// </summary>
	/// <param name="kind">The operation.</param>
	/// <returns><see langword="true"/> when the operation changed the text.</returns>
	bool EditLines(LineEditKind kind);

	/// <summary>
	/// Moves the caret to the bracket that matches the one at the caret.
	/// </summary>
	/// <returns><see langword="true"/> when the caret moved.</returns>
	bool MoveToMatchingBracket();

	/// <summary>
	/// Makes the font of the editor one step larger.
	/// </summary>
	void ZoomIn();

	/// <summary>
	/// Makes the font of the editor one step smaller.
	/// </summary>
	void ZoomOut();

	/// <summary>
	/// Gives the editor the font size of the settings again.
	/// </summary>
	void ResetZoom();

	/// <summary>
	/// Adds a bookmark to the caret line, or removes the one that is there.
	/// </summary>
	void ToggleBookmark();

	/// <summary>
	/// Moves the caret to the next bookmarked line, wrapping to the first one at the end of the document.
	/// </summary>
	/// <returns><see langword="true"/> when the document has a bookmark and the caret moved to it.</returns>
	bool GoToNextBookmark();

	/// <summary>
	/// Moves the caret to the previous bookmarked line, wrapping to the last one at the start of the document.
	/// </summary>
	/// <returns><see langword="true"/> when the document has a bookmark and the caret moved to it.</returns>
	bool GoToPreviousBookmark();

	/// <summary>
	/// Clears every bookmark of the document after the user agreed, through the confirmation callback of the host. Without that
	/// callback nothing is cleared.
	/// </summary>
	/// <returns><see langword="true"/> when the bookmarks were cleared.</returns>
	Task<bool> ClearBookmarksAsync();

	/// <summary>
	/// Reads the stored bookmarks of the document again and puts them on the lines of the text.
	/// </summary>
	/// <returns>A task that completes when the bookmarks were applied or dropped.</returns>
	Task RestoreBookmarksAsync();

	/// <summary>
	/// Opens the find bar, seeded with the selection, or the find and replace bar.
	/// </summary>
	/// <param name="showReplace">Whether the replace row is shown.</param>
	void OpenFindBar(bool showReplace = false);
}
