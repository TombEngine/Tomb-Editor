using Nickelony.Toolkit.LocalPaths;
using System;
using System.Windows;
using TombIDE.ScriptingStudio.Documents.ViewSwitch;
using TombLib.Scripting.Wpf.Editor;

namespace TombIDE.ScriptingStudio.Documents;

/// <summary>
/// What the documents core needs of the editor in a tab, whatever kind it is (phase 5 review #5): the text editor of a script file or a custom editor
/// of a file format (the IrisScript string table).
/// </summary>
/// <remarks>
/// <para>
/// The tab carries an <see cref="IStudioEditor"/> as its tag. Everything that is about a document and not about text (the list of modified documents, the
/// saved tabs, the close and exit prompts) goes through this interface, so a tab of another editor kind is listed, saved and restored like any other. What
/// is about text (the Edit commands, the status bar position, navigation to a range) asks for <see cref="TextView"/> and is unavailable when it is
/// <see langword="null"/>.
/// </para>
/// </remarks>
internal interface IStudioEditor : IDisposable
{
	/// <summary>
	/// Gets the id of the editor kind: <see cref="TextStudioEditor.Id"/> for the text editor, the <c>EditorId</c> of a custom editor contribution otherwise. It is
	/// saved with the tab, so the tab comes back with the same editor.
	/// </summary>
	string EditorId { get; }

	/// <summary>
	/// Gets the element the tab shows.
	/// </summary>
	UIElement Element { get; }

	/// <summary>
	/// Gets the document the editor shows.
	/// </summary>
	DocumentUri? DocumentUri { get; }

	/// <summary>
	/// Gets the text editor behind this editor, or <see langword="null"/> when it is not a text editor.
	/// </summary>
	ScriptEditorView? TextView { get; }

	/// <summary>
	/// Gets a value indicating whether the editor holds a change that it did not publish to the document yet. A box that is open and holds the text of its row is no change; the question only looks.
	/// </summary>
	bool HasPendingEdits { get; }

	/// <summary>
	/// Commits a change that the editor holds in a box that has not committed it yet (a cell of a grid that is still being edited) and leaves the box, as the Enter key does. It is for a
	/// save that the user started, which writes the text: the keyboard focus stays where it was unless the box had it. An editor with no such box does nothing.
	/// </summary>
	void CommitInput() { }

	/// <summary>
	/// Puts the text that a box holds (a cell that is being edited) into the document through the view model, and leaves the box as it is: the same box, caret, selection and focus. It is for the
	/// readers that must not change what the user sees (the drafts, the close of one tab of a document whose other tab stays). An editor with no such box does nothing.
	/// </summary>
	void PushInput() { }

	/// <summary>
	/// Drops the change that a box holds (a cell that is being edited): the answer "Don't save" must stick. An editor with no such box does nothing.
	/// </summary>
	void CancelInput() { }

	/// <summary>
	/// Gets a value indicating whether a box inside the editor is taking the keys (a cell that is being edited): the keys of its own undo and clipboard win over
	/// the commands of the studio while it does.
	/// </summary>
	bool IsTextInputActive => false;

	/// <summary>
	/// Gets the text that follows the file name in the header of the tab, so a tab of a designer is told from the code tab of the same file (WinForms wrote
	/// <c>English.txt [Strings]</c>), or <see langword="null"/> for an editor that adds none.
	/// </summary>
	string? TabSuffix => null;

	/// <summary>
	/// Shows a place of the document in the editor, for an editor that has no text view (the string table selects the row of a line).
	/// </summary>
	/// <param name="line">The zero-based line of the place.</param>
	/// <param name="column">The zero-based column of the place.</param>
	/// <param name="activate">Whether the editor takes the keyboard focus; a jump that was asked not to activate leaves it where it is.</param>
	/// <returns><see langword="true"/> when the editor showed the place.</returns>
	bool Reveal(int line, int column, bool activate = true) => false;
}

/// <summary>
/// The text editor of a file: a <see cref="ScriptEditorView"/> as an <see cref="IStudioEditor"/>.
/// </summary>
/// <param name="view">The view; the editor does not own it, the session disposes it together with its undo recorder.</param>
/// <param name="host">The strip with the button to the designer that holds the view, for a file that can have a designer, or <see langword="null"/> to show the view alone; the editor owns it.</param>
internal sealed class TextStudioEditor(ScriptEditorView view, EditorViewSwitchHost? host = null) : IStudioEditor
{
	/// <summary>
	/// The id of the text editor.
	/// </summary>
	public const string Id = "text";

	/// <inheritdoc/>
	public string EditorId => Id;

	/// <inheritdoc/>
	public UIElement Element => host ?? (UIElement)view;

	/// <inheritdoc/>
	public DocumentUri? DocumentUri => view.DocumentUri;

	/// <inheritdoc/>
	public ScriptEditorView? TextView => view;

	/// <summary>
	/// Gets the strip with the button to the designer that holds the view, or <see langword="null"/> when the view stands alone.
	/// </summary>
	public EditorViewSwitchHost? Host => host;

	/// <inheritdoc/>
	public bool HasPendingEdits => view.DocumentView.HasPendingEdits;

	/// <inheritdoc/>
	public void Dispose()
	{
		// The session disposes the view after its undo recorder, which reads it.
		host?.Dispose();
	}
}
