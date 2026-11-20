#nullable enable

using System.IO;
using Nickelony.Toolkit.TextFiles;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.ScriptingStudio.Controls;
using TombIDE.ScriptingStudio.Editors;
using TombIDE.ScriptingStudio.Editors.ClassicScript.StringEditor;
using TombIDE.ScriptingStudio.UI;
using TombIDE.ScriptingStudio.Workspace;
using Nickelony.CodeKit.Text.Editing;
using Nickelony.CodeKit.Text;
using Nickelony.CodeKit.Documents;
using Nickelony.CodeKit.Documents.FileSystem;
using Nickelony.CodeKit.Documents.Views;
using Nickelony.CodeKit.Documents.Views.Coordination;
using Nickelony.Toolkit.LocalPaths;
using TombLib.Scripting.UI.Bases;
using TombLib.Scripting.UI.Editors;

namespace TombEditor.Tests.ScriptingStudio;

[TestClass]
[TestCategory("TextEditorBaseModernization")]
public sealed class StringTableViewTests
{
	private static readonly TextFileFormat FileFormat = new(
		TextEncoding.Utf8,
		false,
		LineTerminatorStyle.CrLf);

	[TestMethod]
	public void CleanAttach_PreservesCanonicalSourceAndPublishesNothing()
		=> StaTestHelper.RunInSta(() =>
		{
			using var view = new StringEditorView(new Version(1, 0));
			var workspaceView = new StringEditorWorkspaceView(view);
			int publicationCount = 0;
			int workspaceChangeCount = 0;
			int workerCompletionCount = 0;
			view.WorkspaceContentChanged += (_, _) => workspaceChangeCount++;
			view.ContentChangedWorkerRunCompleted += (_, _) => workerCompletionCount++;
			workspaceView.ApplyRequested += (_, _) => publicationCount++;
			DocumentSnapshot snapshot = CreateSnapshot(
				"language.txt",
				"; keep this source comment\r\n\r\n[Strings]\r\nHello", 4);

			DocumentViewOpenResult result = workspaceView.OpenAsync(snapshot).GetAwaiter().GetResult();

			Assert.AreEqual(DocumentViewOpenOutcome.Opened, result.Outcome);
			Assert.AreEqual(snapshot.Content, workspaceView.Text);
			Assert.AreEqual(snapshot.Content, view.WorkspaceCanonicalContent);
			Assert.IsFalse(workspaceView.HasPendingEdits);
			Assert.IsFalse(workspaceView.HasConflict);
			Assert.IsFalse(view.IsContentChanged);
			Assert.AreEqual(0, publicationCount);
			Assert.AreEqual(0, workspaceChangeCount);
			Assert.AreEqual(0, workerCompletionCount);
		});

	[TestMethod]
	public void ApplyEdit_PublishesNormalizedReplacementOnce()
		=> StaTestHelper.RunInSta(() =>
		{
			using var view = new StringEditorView(new Version(1, 0));
			var workspaceView = new StringEditorWorkspaceView(view);
			var requests = new List<DocumentReplaceRequest>();
			workspaceView.ApplyRequested += (_, args) => requests.Add(args.Request);
			DocumentSnapshot snapshot = CreateSnapshot("language.txt", "[Strings]\r\nHello", 4);
			workspaceView.OpenAsync(snapshot).GetAwaiter().GetResult();

			workspaceView.Apply(TextEditKernel.Prepare([new TextEditOperation(TextRange.FromBounds(11, 16), "Changed", 0)]).Edits);

			Assert.AreEqual(1, requests.Count);
			Assert.AreEqual(snapshot.DocumentKey, requests[0].Identity.DocumentKey);
			Assert.AreEqual(snapshot.Version, requests[0].Identity.Version);
			Assert.AreEqual("[Strings]\r\nChanged", requests[0].Content);
			Assert.IsTrue(workspaceView.HasPendingEdits);
			Assert.IsFalse(workspaceView.HasConflict);
		});

	[TestMethod]
	public void BoundRowMutation_PublishesExactlyOnce()
		=> StaTestHelper.RunInSta(() =>
		{
			using var view = new StringEditorView(new Version(1, 0));
			var workspaceView = new StringEditorWorkspaceView(view);
			var requests = new List<DocumentReplaceRequest>();
			workspaceView.ApplyRequested += (_, args) => requests.Add(args.Request);
			workspaceView.OpenAsync(CreateSnapshot("language.txt", "[Strings]\r\nHello", 4)).GetAwaiter().GetResult();

			var viewModel = (StringEditorViewModel)view.DataContext;
			viewModel.Sections[0].Rows[0].StringValue = "Changed";

			Assert.AreEqual(1, requests.Count);
			Assert.IsTrue(requests[0].Content.Contains("Changed", StringComparison.Ordinal));
			Assert.IsTrue(workspaceView.HasPendingEdits);
		});

	[TestMethod]
	public void AcknowledgeApply_ClearsPendingStateAndAdvancesCanonicalView()
		=> StaTestHelper.RunInSta(() =>
		{
			using var view = new StringEditorView(new Version(1, 0));
			var workspaceView = new StringEditorWorkspaceView(view);
			DocumentSnapshot initial = CreateSnapshot("language.txt", "[Strings]\r\nHello", 4);
			workspaceView.OpenAsync(initial).GetAwaiter().GetResult();
			workspaceView.Apply(TextEditKernel.Prepare([new TextEditOperation(TextRange.FromBounds(11, 16), "Local", 0)]).Edits);
			DocumentSnapshot acknowledged = CreateSnapshot(
				"language.txt",
				"[Strings]\r\nCanonical",
				5,
				initial.DocumentKey);

			DocumentViewApplyResult result = workspaceView.AcknowledgeApplyAsync(new DocumentMutationResult(
				DocumentMutationOutcome.Changed,
				new DocumentRequestIdentity(
					acknowledged.DocumentKey,
					acknowledged.DocumentUri,
					acknowledged.Version),
				acknowledged)).GetAwaiter().GetResult();

			Assert.AreEqual(DocumentViewApplyOutcome.Applied, result.Outcome);
			Assert.AreEqual(acknowledged.Content, workspaceView.Text);
			Assert.IsFalse(workspaceView.HasPendingEdits);
			Assert.IsFalse(workspaceView.HasConflict);
		});

	[TestMethod]
	public void RefreshWhilePending_MarksConflictAndRetainsGridModel()
		=> StaTestHelper.RunInSta(() =>
		{
			using var view = new StringEditorView(new Version(1, 0));
			var workspaceView = new StringEditorWorkspaceView(view);
			workspaceView.OpenAsync(CreateSnapshot("language.txt", "[Strings]\r\nHello", 4)).GetAwaiter().GetResult();
			workspaceView.Apply(TextEditKernel.Prepare([new TextEditOperation(TextRange.FromBounds(11, 16), "Local", 0)]).Edits);

			DocumentViewRefreshResult result = workspaceView.RefreshAsync(
				CreateSnapshot("language.txt", "[Strings]\r\nCanonical", 5, workspaceView.DocumentKey)).GetAwaiter().GetResult();

			Assert.AreEqual(DocumentViewRefreshOutcome.MarkedStale, result.Outcome);
			Assert.IsTrue(workspaceView.HasPendingEdits);
			Assert.IsTrue(workspaceView.HasConflict);
			Assert.AreEqual("[Strings]\r\nLocal", workspaceView.Text);
		});

	[TestMethod]
	public void OpenMalformedCanonicalSource_FailsWithoutOpeningView()
		=> StaTestHelper.RunInSta(() =>
		{
			using var view = new StringEditorView(new Version(1, 0));
			var workspaceView = new StringEditorWorkspaceView(view);

			DocumentViewOpenResult result = workspaceView.OpenAsync(
				CreateSnapshot("language.txt", "[ExtraNG]\r\nnot a row", 1)).GetAwaiter().GetResult();

			Assert.AreEqual(DocumentViewOpenOutcome.Unavailable, result.Outcome);
			Assert.AreEqual("ParseFailed", result.Failure!.Code);
			Assert.IsNull(workspaceView.DocumentKey);
			Assert.IsFalse(view.WorkspaceViewAttached);
		});

	[TestMethod]
	public void ControllerOpen_StringEditorAttachesBeforeRegistration()
		=> StaTestHelper.RunInSta(() =>
		{
			string filePath = System.IO.Path.Combine(
				System.IO.Path.GetTempPath(),
				$"tomb-editor-{Guid.NewGuid():N}.txt");
			System.IO.File.WriteAllText(filePath, "[Strings]\r\nDisk");

			try
			{
				var manager = new TestStringDocumentBridge("[Strings]\r\nCanonical");
				var controller = new EditorDocumentController(
					new Version(1, 0),
					string.Empty,
					messageService: null,
					documentManager: manager);
				controller.RegisterDocument(new ScriptingDocumentRegistration(
					EditorType.Strings,
					DocumentMode.Strings,
					static _ => true,
					static _ => true,
					static version => new StringEditorView(version),
					ScriptingDocumentContributions.None));

				controller.OpenFile(filePath);

				var editor = (StringEditorView)controller.CurrentEditor!;
				Assert.AreEqual(string.Empty, manager.ContentBeforeAttach);
				Assert.AreEqual("[Strings]\r\nCanonical", editor.WorkspaceCanonicalContent);
				Assert.AreEqual(1, controller.GetOpenEditors().Count());
				Assert.AreEqual(1, manager.OpenCount);
				controller.TryCloseEditor(editor);
			}
			finally
			{
				System.IO.File.Delete(filePath);
			}
		});

	private static DocumentSnapshot CreateSnapshot(
		string fileName,
		string content,
		long version,
		DocumentKey? documentKey = null)
		=> new(
			documentKey ?? new DocumentKey(Guid.NewGuid()),
			DocumentUri.FromLocalPath(Path.GetFullPath(fileName)),
			fileName,
			version,
			version,
			false,
			new StringTextSnapshot(content),
			FileFormat,
			FileStamp.Missing);

	private sealed class TestStringDocumentBridge : IDocumentViewCoordinator
	{
		private readonly string _content;
		private readonly DocumentKey _documentKey = new(Guid.NewGuid());

		public TestStringDocumentBridge(string content)
		{
			_content = content;
		}

		public int OpenCount { get; private set; }

		public string? ContentBeforeAttach { get; private set; }

		public Task<DocumentViewCoordinatorOpenResult> OpenAsync(
			string? filePath,
			DocumentOpenOptions? options,
			CancellationToken cancellationToken = default)
			=> throw new NotSupportedException();

		public IDocumentReader Documents => throw new NotSupportedException();

		public Task<DocumentViewCoordinatorOpenResult> OpenWithViewAsync(
			string? filePath,
			DocumentOpenOptions? options,
			IDocumentView view,
			CancellationToken cancellationToken = default)
		{
			OpenCount++;
			ContentBeforeAttach = (view as ITextEditTarget)?.Text;
			DocumentSnapshot snapshot = CreateSnapshot(
				filePath ?? string.Empty,
				_content,
				1,
				_documentKey);
			DocumentViewOpenResult attach = view.OpenAsync(snapshot).GetAwaiter().GetResult();

			if (attach.Outcome != DocumentViewOpenOutcome.Opened)
				return Task.FromResult(new DocumentViewCoordinatorOpenResult(DocumentViewCoordinatorOpenOutcome.ViewRejected, snapshot));

			return Task.FromResult(new DocumentViewCoordinatorOpenResult(
				DocumentViewCoordinatorOpenOutcome.Opened,
				snapshot));
		}

		public Task<DocumentViewCoordinatorDocumentResult<DocumentMutationResult>> ReplaceAsync(DocumentReplaceRequest request, CancellationToken cancellationToken = default)
			=> throw new NotSupportedException();

		public Task<DocumentViewCoordinatorUnblockedResult<DocumentMutationResult>> DiscardAsync(DocumentDiscardRequest request, CancellationToken cancellationToken = default)
			=> throw new NotSupportedException();

		public Task<DocumentViewCoordinatorUnblockedResult<DocumentRenameResult>> RenameAsync(
			DocumentRenameRequest request,
			CancellationToken cancellationToken = default)
			=> throw new NotSupportedException();

		public Task<DocumentViewCoordinatorUnblockedResult<DocumentSaveAsResult>> SaveAsAsync(
			DocumentSaveAsRequest request,
			CancellationToken cancellationToken = default)
			=> throw new NotSupportedException();

		public Task<DocumentViewCoordinatorDocumentResult<DocumentDeleteResult>> DeleteAsync(
			DocumentDeleteRequest request,
			CancellationToken cancellationToken = default)
			=> throw new NotSupportedException();

		public Task<DocumentViewCoordinatorFolderResult<DocumentFolderRenameResult>> RenameFolderAsync(
			DocumentFolderRenameRequest request,
			CancellationToken cancellationToken = default)
			=> throw new NotSupportedException();

		public Task<DocumentViewCoordinatorFolderResult<DocumentFolderDeleteResult>> DeleteFolderAsync(
			DocumentFolderDeleteRequest request,
			CancellationToken cancellationToken = default)
			=> throw new NotSupportedException();

		public Task<DocumentViewCoordinatorDocumentResult<DocumentCommitResult>> CommitAsync(
			DocumentCommitRequest request,
			CancellationToken cancellationToken = default)
			=> throw new NotSupportedException();

		public Task<DocumentViewCoordinatorDocumentResult<DocumentReloadResult>> ReloadAsync(
			DocumentReloadRequest request,
			CancellationToken cancellationToken = default)
			=> throw new NotSupportedException();

		public Task<DocumentViewCoordinatorDocumentResult<DocumentConflictResolutionResult>> ResolveExternalConflictAsync(
			DocumentConflictResolutionRequest request,
			CancellationToken cancellationToken = default)
			=> throw new NotSupportedException();

		public Task<DocumentViewCoordinatorPublicationResult> PublishPendingEditsAsync(DocumentUri documentUri, CancellationToken cancellationToken = default)
			=> Task.FromResult(new DocumentViewCoordinatorPublicationResult(DocumentViewSynchronizationResult.Synchronized));

		public event EventHandler<AttachedDocumentChangedEventArgs>? AttachedDocumentChanged { add { } remove { } }

		public IReadOnlyList<DocumentSnapshot> AttachedDocuments => [];

		public IReadOnlyList<IDocumentView> GetAttachedViews(DocumentUri? documentUri)
			=> throw new NotSupportedException();

		public bool IsViewAttached(IDocumentView view)
			=> throw new NotSupportedException();

		public Task<DocumentViewCoordinatorDocumentResult<DocumentReleaseResult>> ReleaseAsync(
			DocumentReleaseRequest request,
			CancellationToken cancellationToken = default)
			=> throw new NotSupportedException();

		public Task<DocumentViewCoordinatorOpenResult> AttachViewAsync(DocumentUri documentUri, IDocumentView view, CancellationToken cancellationToken = default)
			=> throw new NotSupportedException();

		public Task<DocumentViewCoordinatorOpenResult> CreateUntitledWithViewAsync(string initialText, DocumentOpenOptions? options, IDocumentView view, CancellationToken cancellationToken = default)
			=> throw new NotSupportedException();

		public void DetachView(IDocumentView view) { }

		public Task StopAsync() => Task.CompletedTask;

		public ValueTask DisposeAsync() => ValueTask.CompletedTask;
	}
}
