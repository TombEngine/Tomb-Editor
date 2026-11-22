#nullable enable

using Nickelony.CodeKit.Documents.Replacement;
using Nickelony.CodeKit.Editor.Wpf.Text;
using Nickelony.CodeKit.LanguageFeatures.Editing;
using Nickelony.CodeKit.Text;
using Nickelony.Toolkit.LocalPaths;
using System;
using System.Collections.Generic;
using TombLib.Scripting.UI.Bases;
using TombLib.Scripting.UI.Editing;
using TombLib.Scripting.UI.Editors;

namespace TombIDE.ScriptingStudio.TextEditing;

/// <summary>
/// Applies the snapshot-based workspace edits of the language writers to an editor that is already open, in one undo step. The
/// current studio's silent actions use it in place of the old editor-driven writers (decision T23: mechanical fix).
/// </summary>
internal static class EditorWorkspaceEdits
{
	/// <summary>
	/// Creates a snapshot of the current text of an editor.
	/// </summary>
	public static ITextSnapshot CreateSnapshot(TextEditorBase editor)
		=> new TextDocumentSnapshot(editor.Document);

	/// <summary>
	/// Gets the document URI of the file an editor shows.
	/// </summary>
	public static DocumentUri GetDocumentUri(TextEditorBase editor)
		=> DocumentUri.FromLocalPath(editor.FilePath);

	/// <summary>
	/// Applies a workspace edit to the given editor.
	/// </summary>
	/// <param name="host">The host that preserves the selected editor.</param>
	/// <param name="editor">The editor that owns the document the edit was computed from.</param>
	/// <param name="edit">The edit, or <see langword="null"/> when the writer had nothing to change.</param>
	/// <returns><see langword="true"/> when the edit was applied; <see langword="false"/> for no edit or a failed application.</returns>
	public static bool Apply(ITextEditorHost host, TextEditorBase editor, WorkspaceEdit? edit)
	{
		if (edit is null || !edit.HasChanges)
			return false;

		var applier = new TextWorkspaceEditApplier(new PinnedEditorHost(host, editor));

		return applier.Apply(edit).Outcome == DocumentReplacementOutcome.Completed;
	}

	/// <summary>
	/// Applies a workspace edit to the given editor and scrolls to a line relative to its first edit.
	/// </summary>
	/// <param name="host">The host that preserves the selected editor.</param>
	/// <param name="editor">The editor that owns the document the edit was computed from.</param>
	/// <param name="edit">The edit, or <see langword="null"/> when the writer had nothing to change.</param>
	/// <param name="linesAfterFirstEdit">The scroll target: the one-based line of the first edit plus this many lines.</param>
	/// <returns><see langword="true"/> when the edit was applied.</returns>
	public static bool ApplyAndScroll(ITextEditorHost host, TextEditorBase editor, WorkspaceEdit? edit, int linesAfterFirstEdit = 0)
	{
		if (edit is null || !Apply(host, editor, edit))
			return false;

		editor.ScrollToLine(edit.DocumentEdits[0].TextEdits[0].Range.Start.Line + 1 + linesAfterFirstEdit);

		return true;
	}

	// The applier opens its target by path; every edit of a silent action targets the one editor that was just opened.
	private sealed class PinnedEditorHost : ITextEditorHost
	{
		private readonly ITextEditorHost _host;
		private readonly TextEditorBase _editor;

		public PinnedEditorHost(ITextEditorHost host, TextEditorBase editor)
		{
			_host = host;
			_editor = editor;
		}

		public TextEditorBase OpenTextEditor(string filePath, EditorType editorType = EditorType.Default, bool openSourceView = false)
			=> _editor;

		public IReadOnlyList<IEditorControl> GetOpenEditors(string filePath)
			=> _host.GetOpenEditors(filePath);

		public TResult ExecutePreservingSelection<TResult>(Func<TResult> action)
			=> _host.ExecutePreservingSelection(action);
	}
}
