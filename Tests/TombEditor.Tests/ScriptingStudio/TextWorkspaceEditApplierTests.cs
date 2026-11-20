using Nickelony.CodeKit.LanguageFeatures.SemanticTokens;
using Nickelony.CodeKit.LanguageFeatures.Diagnostics;
using Nickelony.Toolkit.LocalPaths;
using ICSharpCode.AvalonEdit.Document;
using Moq;
using Nickelony.CodeKit.Editor.Wpf;
using Nickelony.CodeKit.Text.Editing;
using Nickelony.CodeKit.Text;
using Nickelony.CodeKit.LanguageFeatures.Editing;
using Nickelony.CodeKit.Documents.Replacement;
using Nickelony.Lsp.Provider.Abstractions;
using System;
using System.Collections.Generic;
using System.Linq;
using TombLib.Scripting.UI.Bases;
using TombLib.Scripting.UI.Editors;
using TombLib.Scripting.UI.Editing;
using TombLib.Scripting.Lua;

namespace TombEditor.Tests.ScriptingStudio;

[TestClass]
public sealed class TextWorkspaceEditApplierTests
{
	[TestMethod]
	public void Apply_MultipleFilesSynchronizesOpenEditorsAndReplaysSnapshots()
	{
		StaTestHelper.RunInSta(() =>
		{
			var firstEditor = CreateEditor(@"C:\Scripts\first.lua", "first");
			var firstMirror = CreateEditor(@"C:\Scripts\first.lua", "first");
			var secondEditor = CreateEditor(@"C:\Scripts\second.lua", "second");
			var host = new TestEditorHost(firstEditor, firstMirror, secondEditor);
			var applier = new TextWorkspaceEditApplier(host);

			try
			{
				var workspaceEdit = new WorkspaceEdit(
					[
						new TextDocumentEdit(DocumentUri.FromLocalPath(@"C:\Scripts\first.lua"), [CreateEdit(1, 1, 1, 6, "changed")]),
						new TextDocumentEdit(DocumentUri.FromLocalPath(@"C:\Scripts\second.lua"), [CreateEdit(1, 1, 1, 7, "updated")])
					]);

				DocumentReplacementResult result = applier.Apply(workspaceEdit);

				Assert.AreEqual(DocumentReplacementOutcome.Completed, result.Outcome);
				Assert.IsTrue(result.Changes.HasChanges);
				Assert.AreEqual(2, result.TargetResults.Count);
				CollectionAssert.AreEquivalent(
					new[] { DocumentUri.FromLocalPath(@"C:\Scripts\first.lua"), DocumentUri.FromLocalPath(@"C:\Scripts\second.lua") },
					result.ChangedDocumentUris.ToArray());
				Assert.AreEqual("changed", firstEditor.Text);
				Assert.AreEqual("changed", firstMirror.Text);
				Assert.AreEqual("updated", secondEditor.Text);

				applier.ApplyBeforeSnapshot(result.Changes);
				Assert.AreEqual("first", firstEditor.Text);
				Assert.AreEqual("first", firstMirror.Text);
				Assert.AreEqual("second", secondEditor.Text);

				applier.ApplyAfterSnapshot(result.Changes);
				Assert.AreEqual("changed", firstEditor.Text);
				Assert.AreEqual("changed", firstMirror.Text);
				Assert.AreEqual("updated", secondEditor.Text);
			}
			finally
			{
				firstEditor.Dispose();
				firstMirror.Dispose();
				secondEditor.Dispose();
			}
		});
	}

	[TestMethod]
	public void Apply_UsesDeterministicTargetOrder()
	{
		StaTestHelper.RunInSta(() =>
		{
			var firstEditor = CreateEditor(@"C:\Scripts\first.lua", "first");
			var secondEditor = CreateEditor(@"C:\Scripts\second.lua", "second");
			var applier = new TextWorkspaceEditApplier(new TestEditorHost(firstEditor, secondEditor));

			try
			{
				var workspaceEdit = new WorkspaceEdit(
					[
						new TextDocumentEdit(DocumentUri.FromLocalPath(@"C:\Scripts\second.lua"), [CreateEdit(1, 1, 1, 7, "updated")]),
						new TextDocumentEdit(DocumentUri.FromLocalPath(@"C:\Scripts\first.lua"), [CreateEdit(1, 1, 1, 6, "changed")])
					]);

				DocumentReplacementResult result = applier.Apply(workspaceEdit);

				CollectionAssert.AreEqual(
					new[] { DocumentUri.FromLocalPath(@"C:\Scripts\first.lua"), DocumentUri.FromLocalPath(@"C:\Scripts\second.lua") },
					result.TargetResults.Select(target => target.DocumentUri).ToArray());
				CollectionAssert.AreEqual(
					new[] { DocumentUri.FromLocalPath(@"C:\Scripts\first.lua"), DocumentUri.FromLocalPath(@"C:\Scripts\second.lua") },
					result.Changes.DocumentChanges.Select(change => change.DocumentUri).ToArray());
			}
			finally
			{
				firstEditor.Dispose();
				secondEditor.Dispose();
			}
		});
	}

	[TestMethod]
	public void Apply_InvalidRange_RejectsBeforeMutatingAnyFile()
	{
		StaTestHelper.RunInSta(() =>
		{
			var firstEditor = CreateEditor(@"C:\Scripts\first.lua", "first");
			var secondEditor = CreateEditor(@"C:\Scripts\second.lua", "second");
			var host = new TestEditorHost(firstEditor, secondEditor);
			var applier = new TextWorkspaceEditApplier(host);

			try
			{
				var workspaceEdit = new WorkspaceEdit(
					[
						new TextDocumentEdit(DocumentUri.FromLocalPath(@"C:\Scripts\first.lua"), [CreateEdit(1, 1, 1, 6, "changed")]),
						new TextDocumentEdit(DocumentUri.FromLocalPath(@"C:\Scripts\second.lua"), [CreateEdit(2, 1, 2, 2, "invalid")])
					]);

				DocumentReplacementResult result = applier.Apply(workspaceEdit);
				Assert.AreEqual(DocumentReplacementOutcome.ValidationFailed, result.Outcome);
				Assert.IsFalse(result.Changes.HasChanges);
				Assert.AreEqual(0, result.ChangedDocumentUris.Count);
				Assert.AreEqual(0, result.UnknownDocumentUris.Count);
				Assert.AreEqual("first", firstEditor.Text);
				Assert.AreEqual("second", secondEditor.Text);
			}
			finally
			{
				firstEditor.Dispose();
				secondEditor.Dispose();
			}
		});
	}

	[TestMethod]
	public void Apply_OverlappingEdits_RejectsBeforeMutatingTheEditor()
	{
		StaTestHelper.RunInSta(() =>
		{
			var editor = CreateEditor(@"C:\Scripts\overlap.lua", "abcdef");
			var host = new TestEditorHost(editor);
			var applier = new TextWorkspaceEditApplier(host);

			try
			{
				var workspaceEdit = new WorkspaceEdit(
					[
						new TextDocumentEdit(DocumentUri.FromLocalPath(@"C:\Scripts\overlap.lua"), [
							CreateEdit(1, 2, 1, 5, "X"),
							CreateEdit(1, 3, 1, 4, "Y")
						])
					]);

				DocumentReplacementResult result = applier.Apply(workspaceEdit);
				Assert.AreEqual(DocumentReplacementOutcome.ValidationFailed, result.Outcome);
				Assert.IsFalse(result.Changes.HasChanges);
				Assert.AreEqual("abcdef", editor.Text);
			}
			finally
			{
				editor.Dispose();
			}
		});
	}

	[TestMethod]
	public void Apply_NoOpEdit_CompletesWithoutAChangeSet()
	{
		StaTestHelper.RunInSta(() =>
		{
			var editor = CreateEditor(@"C:\Scripts\no-op.lua", "same");
			var applier = new TextWorkspaceEditApplier(new TestEditorHost(editor));

			try
			{
				var workspaceEdit = new WorkspaceEdit(
					[new TextDocumentEdit(DocumentUri.FromLocalPath(@"C:\Scripts\no-op.lua"), [CreateEdit(1, 1, 1, 5, "same")])]);

				DocumentReplacementResult result = applier.Apply(workspaceEdit);

				Assert.AreEqual(DocumentReplacementOutcome.Completed, result.Outcome);
				Assert.IsFalse(result.Changes.HasChanges);
				Assert.AreEqual(1, result.PreparedOperationCount);
				Assert.AreEqual(DocumentReplacementTargetOutcome.Applied, result.TargetResults[0].Outcome);
				Assert.AreEqual("same", editor.Text);
			}
			finally
			{
				editor.Dispose();
			}
		});
	}

	[TestMethod]
	public void Apply_RestoresCapturedSelectionAfterAllTargetsApply()
	{
		StaTestHelper.RunInSta(() =>
		{
			var editor = CreateEditor(@"C:\Scripts\selection.lua", "abcdef");
			editor.Select(1, 2);
			editor.CaretOffset = 3;
			var applier = new TextWorkspaceEditApplier(new TestEditorHost(editor));

			try
			{
				var workspaceEdit = new WorkspaceEdit(
					[new TextDocumentEdit(DocumentUri.FromLocalPath(@"C:\Scripts\selection.lua"), [CreateEdit(1, 1, 1, 1, "X")])]);

				applier.Apply(workspaceEdit, TextWorkspaceEditSelectionState.Capture(editor, editor.FilePath));

				Assert.AreEqual("Xabcdef", editor.Text);
				Assert.AreEqual(2, editor.SelectionStart);
				Assert.AreEqual(2, editor.SelectionLength);
				Assert.AreEqual(4, editor.CaretOffset);
			}
			finally
			{
				editor.Dispose();
			}
		});
	}

	[TestMethod]
	public void Apply_UnsupportedTargetCapability_FailsBeforeMutation()
	{
		StaTestHelper.RunInSta(() =>
		{
			var editor = CreateEditor(@"C:\Scripts\unsupported.lua", "before");
			var host = new TestEditorHost(editor);
			host.SetTarget(editor, new UnversionedTarget("before"));
			var applier = new TextWorkspaceEditApplier(host);

			try
			{
				var workspaceEdit = new WorkspaceEdit(
					[new TextDocumentEdit(DocumentUri.FromLocalPath(@"C:\Scripts\unsupported.lua"), [CreateEdit(1, 1, 1, 7, "changed")])]);

				DocumentReplacementResult result = applier.Apply(workspaceEdit);

				Assert.AreEqual(DocumentReplacementOutcome.ValidationFailed, result.Outcome);
				Assert.AreEqual("before", editor.Text);
				Assert.AreEqual("UnsupportedTargetCapability", result.Failure?.Code);

				// A pre-mutation validation failure carries no per-target results: the failure and the
				// diagnostics are the payload (DocumentReplacementResult.ValidationFailed).
				Assert.AreEqual(0, result.TargetResults.Count);
			}
			finally
			{
				editor.Dispose();
			}
		});
	}

	[TestMethod]
	public void Apply_RuntimeFailureReportsChangedAndUnknownTargets()
	{
		StaTestHelper.RunInSta(() =>
		{
			var firstEditor = CreateEditor(@"C:\Scripts\first.lua", "first");
			var secondEditor = CreateEditor(@"C:\Scripts\second.lua", "second");
			var host = new TestEditorHost(firstEditor, secondEditor);
			host.SetTarget(secondEditor, new PartiallyMutatingThrowingTarget("second"));
			var applier = new TextWorkspaceEditApplier(host);

			try
			{
				var workspaceEdit = new WorkspaceEdit(
					[
						new TextDocumentEdit(DocumentUri.FromLocalPath(@"C:\Scripts\first.lua"), [CreateEdit(1, 1, 1, 6, "changed")]),
						new TextDocumentEdit(DocumentUri.FromLocalPath(@"C:\Scripts\second.lua"), [CreateEdit(1, 1, 1, 7, "updated")])
					]);

				DocumentReplacementResult result = applier.Apply(workspaceEdit);

				Assert.AreEqual(DocumentReplacementOutcome.PartiallyApplied, result.Outcome);
				CollectionAssert.Contains(result.ChangedDocumentUris.ToArray(), DocumentUri.FromLocalPath(@"C:\Scripts\first.lua"));
				CollectionAssert.Contains(result.UnknownDocumentUris.ToArray(), DocumentUri.FromLocalPath(@"C:\Scripts\second.lua"));
				Assert.AreEqual("changed", firstEditor.Text);
				Assert.AreEqual(2, result.TargetResults.Count);
				Assert.AreEqual(DocumentReplacementTargetOutcome.StateUnknown, result.TargetResults[1].Outcome);
				Assert.AreEqual(1, result.Changes.DocumentChanges.Count);
			}
			finally
			{
				firstEditor.Dispose();
				secondEditor.Dispose();
			}
		});
	}

	private static LuaEditor CreateEditor(string filePath, string content)
		=> new(new Version(1, 0)) { FilePath = filePath, Content = content };

	// Test convenience: the parameters use one-based editor coordinates; the contract range is zero-based.
	private static TextEdit CreateEdit(int startLine, int startColumn, int endLine, int endColumn, string newText)
		=> new(new TextPositionRange(
			new TextPosition(startLine - 1, startColumn - 1),
			new TextPosition(endLine - 1, endColumn - 1)), newText);

	private sealed class TestEditorHost(params LuaEditor[] editors) : ITextEditorHost
	{
		private readonly IReadOnlyList<LuaEditor> _editors = editors;
		private readonly Dictionary<TextEditorBase, ITextEditTarget> _targets = [];

		public TextEditorBase OpenTextEditor(string filePath, EditorType editorType = EditorType.Default, bool openSourceView = false)
			=> _editors.First(editor => string.Equals(editor.FilePath, filePath, StringComparison.OrdinalIgnoreCase));

		public IReadOnlyList<IEditorControl> GetOpenEditors(string filePath)
			=> _editors
				.Where(editor => string.Equals(editor.FilePath, filePath, StringComparison.OrdinalIgnoreCase))
				.Cast<IEditorControl>()
				.ToArray();

		public TResult ExecutePreservingSelection<TResult>(Func<TResult> action)
			=> action();

		public void SetTarget(TextEditorBase editor, ITextEditTarget target)
		{
			_targets[editor] = target;
		}

		public ITextEditTarget GetTextEditTarget(TextEditorBase editor)
			=> _targets.TryGetValue(editor, out ITextEditTarget? target)
				? target
				: editor.GetCodeEditor().EditTarget;
	}

	private sealed class UnversionedTarget(string initialText) : ITextEditTarget
	{
		public string Text { get; private set; } = initialText;

		public void Apply(PreparedTextEdits edits)
		{
			Text = "changed";
		}
	}

	private sealed class PartiallyMutatingThrowingTarget(string initialText) : ITextEditTarget, ITextEditVersionSource
	{
		private string _text = initialText;
		private bool _hasApplied;

		public string Text => _hasApplied
			? throw new InvalidOperationException("The target state is unavailable after the runtime failure.")
			: _text;

		public long Version { get; private set; }

		public long CaptureVersion() => Version;

		public void Apply(PreparedTextEdits edits)
		{
			_text = "updated";
			Version++;
			_hasApplied = true;
			throw new InvalidOperationException("Synthetic target failure.");
		}
	}
}