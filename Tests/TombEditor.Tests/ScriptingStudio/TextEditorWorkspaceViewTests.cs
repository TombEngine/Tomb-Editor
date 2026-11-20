#nullable enable

using System.IO;
using Nickelony.Toolkit.LocalPaths;
using ICSharpCode.AvalonEdit.Document;
using Nickelony.CodeKit.Documents;
using Nickelony.CodeKit.Documents.FileSystem;
using Nickelony.CodeKit.Documents.Views;
using Nickelony.CodeKit.Editor.Wpf;
using Nickelony.CodeKit.Text;
using Nickelony.CodeKit.Text.Editing;
using Nickelony.Toolkit.TextFiles;
using TombIDE.ScriptingStudio.TextEditing;
using TombLib.Scripting.UI.Bases;

namespace TombEditor.Tests.ScriptingStudio;

[TestClass]
[TestCategory("TextEditorBaseModernization")]
public sealed class TextEditorWorkspaceViewTests
{
	private static readonly TextFileFormat FileFormat = new(
		TextEncoding.Utf8,
		false,
		LineTerminatorStyle.Lf);

	[TestMethod]
	public void AttachRefreshAndAcknowledge_SuppressPublicationAndMaintainState()
		=> StaTestHelper.RunInSta(() =>
		{
			var editor = CreateEditor();
			var view = new TextEditorWorkspaceView(editor, new FakeViewHost(editor));
			var requests = new List<DocumentReplaceRequest>();
			view.ApplyRequested += (_, args) => requests.Add(args.Request);

			DocumentSnapshot initial = CreateSnapshot(
				"script.txt",
				"initial",
				version: 4);
			DocumentViewOpenResult attach = view.OpenAsync(initial).GetAwaiter().GetResult();

			Assert.AreEqual(DocumentViewOpenOutcome.Opened, attach.Outcome);
			Assert.AreEqual("initial", editor.Text);
			Assert.AreEqual(initial.DocumentUri, view.DocumentUri);
			Assert.AreEqual(initial.DocumentKey, view.DocumentKey);
			Assert.IsFalse(view.HasPendingEdits);
			Assert.IsFalse(view.HasConflict);
			Assert.AreEqual(0, requests.Count);

			DocumentSnapshot refreshed = CreateSnapshot(
				"script.txt",
				"refreshed",
				version: 5,
				documentKey: initial.DocumentKey);
			DocumentViewRefreshResult refresh = view.RefreshAsync(refreshed).GetAwaiter().GetResult();

			Assert.AreEqual(DocumentViewRefreshOutcome.Refreshed, refresh.Outcome);
			Assert.AreEqual("refreshed", editor.Text);
			Assert.AreEqual(0, requests.Count);

			DocumentMutationResult acknowledgement = new(
				DocumentMutationOutcome.Changed,
				new DocumentRequestIdentity(refreshed.DocumentKey, refreshed.DocumentUri, refreshed.Version),
				CreateSnapshot(
					"script.txt",
					"acknowledged",
					version: 6,
					documentKey: refreshed.DocumentKey));
			DocumentViewApplyResult acknowledgedResult = view.AcknowledgeApplyAsync(acknowledgement).GetAwaiter().GetResult();

			Assert.AreEqual(DocumentViewApplyOutcome.Applied, acknowledgedResult.Outcome);
			Assert.AreEqual("acknowledged", editor.Text);
			Assert.AreEqual(0, requests.Count);

			editor.Text = "next";
			Assert.AreEqual(6, requests[0].Identity.Version);
		});

	[TestMethod]
	public void UserMutation_PublishesExactlyOneVersionedRequest()
		=> StaTestHelper.RunInSta(() =>
		{
			var editor = CreateEditor();
			var view = new TextEditorWorkspaceView(editor, new FakeViewHost(editor));
			var requests = new List<DocumentReplaceRequest>();
			view.ApplyRequested += (_, args) => requests.Add(args.Request);

			DocumentSnapshot initial = CreateSnapshot("script.txt", "initial", version: 4);
			view.OpenAsync(initial).GetAwaiter().GetResult();
			editor.Text = "changed";

			Assert.AreEqual(1, requests.Count);
			Assert.AreEqual(initial.DocumentKey, requests[0].Identity.DocumentKey);
			Assert.AreEqual(initial.DocumentUri, requests[0].Identity.DocumentUri);
			Assert.AreEqual(initial.Version, requests[0].Identity.Version);
			Assert.AreEqual("changed", requests[0].Content);
			Assert.IsTrue(view.HasPendingEdits);
			Assert.IsFalse(view.HasConflict);
		});

	[TestMethod]
	public void ApplyPreparedOperations_SuppressesFeedbackAndPreservesUndoState()
		=> StaTestHelper.RunInSta(() =>
		{
			var editor = CreateEditor();
			var view = new TextEditorWorkspaceView(editor, new FakeViewHost(editor));
			var requests = new List<DocumentReplaceRequest>();
			view.ApplyRequested += (_, args) => requests.Add(args.Request);

			view.OpenAsync(CreateSnapshot("script.txt", "initial", version: 4)).GetAwaiter().GetResult();
			view.Apply(TextEditKernel.Prepare([new TextEditOperation(TextRange.FromBounds(0, "initial".Length), "changed", 0)]).Edits);

			Assert.AreEqual("changed", view.Text);
			Assert.AreEqual(1, requests.Count);
			Assert.AreEqual("changed", requests[0].Content);
			Assert.IsTrue(view.HasPendingEdits);
			Assert.IsTrue(editor.CanUndo);

			editor.Undo();
			Assert.AreEqual("initial", view.Text);
			Assert.AreEqual(2, requests.Count);
			Assert.AreEqual("initial", requests[1].Content);

			editor.Redo();
			Assert.AreEqual("changed", view.Text);
			Assert.AreEqual(3, requests.Count);
			Assert.AreEqual("changed", requests[2].Content);
		});

	[TestMethod]
	public void StaleAcknowledgement_MarksConflictAndRetainsLocalText()
		=> StaTestHelper.RunInSta(() =>
		{
			var editor = CreateEditor();
			var view = new TextEditorWorkspaceView(editor, new FakeViewHost(editor));
			DocumentSnapshot initial = CreateSnapshot("script.txt", "initial", version: 4);
			view.OpenAsync(initial).GetAwaiter().GetResult();
			editor.Text = "local";

			DocumentMutationResult stale = new(
				DocumentMutationOutcome.StaleDocument,
				new DocumentRequestIdentity(initial.DocumentKey, initial.DocumentUri, initial.Version),
				CreateSnapshot("script.txt", "canonical", version: 5, documentKey: initial.DocumentKey));
			DocumentViewApplyResult result = view.AcknowledgeApplyAsync(stale).GetAwaiter().GetResult();

			Assert.AreEqual(DocumentViewApplyOutcome.Failed, result.Outcome);
			Assert.AreEqual("local", editor.Text);
			Assert.IsTrue(view.HasPendingEdits);
			Assert.IsTrue(view.HasConflict);
		});

	[TestMethod]
	public void DeleteLeases_NestAndTheLastReleaseRestoresTheReadOnlyState()
		=> StaTestHelper.RunInSta(() =>
		{
			var editor = CreateEditor();
			var view = new TextEditorWorkspaceView(editor, new FakeViewHost(editor));
			view.OpenAsync(CreateSnapshot("script.txt", "initial", version: 4)).GetAwaiter().GetResult();

			Assert.AreEqual(DocumentViewDeleteLeaseOutcome.Entered, view.EnterDeleteLeaseAsync().GetAwaiter().GetResult().Outcome);
			Assert.AreEqual(DocumentViewDeleteLeaseOutcome.Entered, view.EnterDeleteLeaseAsync().GetAwaiter().GetResult().Outcome);
			Assert.IsTrue(editor.IsReadOnly);

			Assert.AreEqual(DocumentViewDeleteLeaseOutcome.Released, view.ReleaseDeleteLeaseAsync().GetAwaiter().GetResult().Outcome);
			Assert.IsTrue(editor.IsReadOnly);

			Assert.AreEqual(DocumentViewDeleteLeaseOutcome.Released, view.ReleaseDeleteLeaseAsync().GetAwaiter().GetResult().Outcome);
			Assert.IsFalse(editor.IsReadOnly);

			Assert.AreEqual(DocumentViewDeleteLeaseOutcome.Released, view.ReleaseDeleteLeaseAsync().GetAwaiter().GetResult().Outcome);
			Assert.IsFalse(editor.IsReadOnly);
		});

	[TestMethod]
	public void Detach_ClearsActiveEditTargetOnlyWhenItStillOwnsTheTarget()
		=> StaTestHelper.RunInSta(() =>
		{
			var editor = CreateEditor();
			var host = new FakeViewHost(editor);
			var view = new TextEditorWorkspaceView(editor, host);

			view.OpenAsync(CreateSnapshot("script.txt", "initial", version: 4)).GetAwaiter().GetResult();
			Assert.AreSame(view, host.ActiveEditTarget);

			view.CloseAsync().GetAwaiter().GetResult();
			Assert.IsNull(host.ActiveEditTarget);

			var secondView = new TextEditorWorkspaceView(editor, host);
			secondView.OpenAsync(CreateSnapshot("script.txt", "initial", version: 4)).GetAwaiter().GetResult();
			var otherTarget = editor.GetCodeEditor().EditTarget;
			host.ActiveEditTarget = otherTarget;

			secondView.CloseAsync().GetAwaiter().GetResult();
			Assert.AreSame(otherTarget, host.ActiveEditTarget);
		});

	[TestMethod]
	public void FailedOpen_DoesNotLeaveHostBoundToStaleViewTarget()
		=> StaTestHelper.RunInSta(() =>
		{
			var editor = CreateEditor();
			var host = new FakeViewHost(editor) { ThrowOnApplyAuthoritativeContent = true };
			var view = new TextEditorWorkspaceView(editor, host);

			DocumentViewOpenResult attach = view.OpenAsync(CreateSnapshot("script.txt", "canonical", version: 4)).GetAwaiter().GetResult();

			Assert.AreEqual(DocumentViewOpenOutcome.Unavailable, attach.Outcome);
			Assert.IsNotNull(attach.Failure);
			Assert.IsNull(host.ActiveEditTarget);
		});

	[TestMethod]
	public void PlainTextEditor_ConstructsAndEditsWithoutWorkspaceIntegrationTypes()
		=> StaTestHelper.RunInSta(() =>
		{
			using var editor = new PlainTextEditor();

			editor.Text = "initial";
			editor.IsContentChanged = true;

			Assert.AreEqual("initial", editor.Text);
			Assert.IsTrue(editor.IsContentChanged);
			Assert.IsNull(editor.WorkspaceEditTarget);
		});

	private static ICSharpCode.AvalonEdit.TextEditor CreateEditor()
		=> new() { Document = new TextDocument(string.Empty) };

	private static DocumentSnapshot CreateSnapshot(
		string fileName,
		string content,
		long version,
		DocumentKey? documentKey = null)
	{
		return new DocumentSnapshot(
			documentKey ?? new DocumentKey(Guid.NewGuid()),
			DocumentUri.FromLocalPath(Path.GetFullPath(fileName)),
			fileName,
			version,
			version,
			false,
			new StringTextSnapshot(content),
			FileFormat,
			FileStamp.Missing);
	}

	private sealed class FakeViewHost : IAvalonEditWorkspaceViewHost
	{
		private readonly ICSharpCode.AvalonEdit.TextEditor _editor;

		public FakeViewHost(ICSharpCode.AvalonEdit.TextEditor editor)
		{
			_editor = editor;
		}

		public bool ThrowOnApplyAuthoritativeContent { get; init; }

		public ITextEditTarget? ActiveEditTarget { get; set; }

		public string FilePath { get; set; } = string.Empty;

		public bool IsContentChanged { get; set; }

		public void ApplyAuthoritativeContent(string filePath, string content)
		{
			if (ThrowOnApplyAuthoritativeContent)
				throw new InvalidOperationException("Simulated authoritative content failure.");

			FilePath = filePath;
			_editor.Text = content;
		}

		public void ApplyAuthoritativeBaseline(string filePath, string content)
		{
			FilePath = filePath;
		}

		public void RecordPersistedContent(string content)
		{
		}

		public void ProcessContentChange(string content)
		{
		}
	}
}
