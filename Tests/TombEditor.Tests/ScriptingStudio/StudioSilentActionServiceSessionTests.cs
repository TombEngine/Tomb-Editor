#nullable enable

using System.IO;
using Moq;
using Nickelony.Toolkit.TextFiles;
using System;
using Nickelony.CodeKit.Text;
using Nickelony.CodeKit.Documents;
using Nickelony.CodeKit.Documents.FileSystem;
using Nickelony.CodeKit.Documents.Views;
using Nickelony.CodeKit.Documents.Views.Coordination;
using Nickelony.Toolkit.LocalPaths;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.ScriptingStudio.Controls;
using TombIDE.ScriptingStudio.Editors;
using TombIDE.ScriptingStudio.Shell;
using TombIDE.ScriptingStudio.TextEditing;
using TombLib.Scripting.UI.Editors;

namespace TombEditor.Tests.ScriptingStudio;

[TestClass]
[TestCategory("TextEditorBaseModernization")]
public sealed class StudioSilentActionServiceSessionTests
{
	private static readonly TextFileFormat FileFormat = new(
		TextEncoding.Utf8,
		false,
		LineTerminatorStyle.Lf);

	[TestMethod]
	public void ExistingDirtyEditor_SessionCompletionDoesNotSaveOrCloseEditor()
		=> StaTestHelper.RunInSta(() =>
		{
			const string filePath = "C:\\Scripts\\dirty.lua";
			var editor = new Mock<IEditorControl>();
			editor.SetupGet(control => control.IsContentChanged).Returns(true);
			var documentController = new Mock<IEditorDocumentController>();
			documentController
				.Setup(controller => controller.FindEditor(filePath, EditorType.Default))
				.Returns(editor.Object);
			documentController.Setup(controller => controller.ContainsEditor(It.IsAny<IEditorControl>())).Returns(true);
			var hostOperations = new Mock<IScriptingHostOperations>();
			var viewHost = new TestViewHost();
			var documentManager = new TestDocumentBridge(CreateSnapshot(filePath));
			var service = new StudioSilentActionService(
				documentController.Object,
				hostOperations.Object,
				viewHost,
				documentManager);

			SilentActionFileState fileState = service.CaptureFileState(filePath);
			SilentActionCompletion completion = service.CreateCompletion(fileState);
			service.Complete(false, completion);

			documentController.Verify(controller => controller.SaveFile(It.IsAny<IEditorControl>()), Times.Never);
			documentController.Verify(controller => controller.TryCloseEditor(It.IsAny<IEditorControl>()), Times.Never);
			Assert.AreEqual(1, viewHost.Session.DisposeCount);
		});

	[TestMethod]
	public void ExistingCleanEditor_SessionCompletionSavesButDoesNotCloseEditor()
		=> StaTestHelper.RunInSta(() =>
		{
			const string filePath = "C:\\Scripts\\clean.lua";
			var editor = new Mock<IEditorControl>();
			editor.SetupGet(control => control.IsContentChanged).Returns(false);
			var documentController = new Mock<IEditorDocumentController>();
			documentController
				.Setup(controller => controller.FindEditor(filePath, EditorType.Default))
				.Returns(editor.Object);
			documentController.Setup(controller => controller.ContainsEditor(It.IsAny<IEditorControl>())).Returns(true);
			var hostOperations = new Mock<IScriptingHostOperations>();
			var viewHost = new TestViewHost();
			var documentManager = new TestDocumentBridge(CreateSnapshot(filePath));
			var service = new StudioSilentActionService(
				documentController.Object,
				hostOperations.Object,
				viewHost,
				documentManager);

			SilentActionFileState fileState = service.CaptureFileState(filePath);
			SilentActionCompletion completion = service.CreateCompletion(fileState);
			service.Complete(false, completion);

			documentController.Verify(controller => controller.SaveFile(editor.Object), Times.Once);
			documentController.Verify(controller => controller.TryCloseEditor(It.IsAny<IEditorControl>()), Times.Never);
			Assert.AreEqual(1, viewHost.Session.DisposeCount);
		});

	private static DocumentSnapshot CreateSnapshot(string filePath)
		=> new(
			new DocumentKey(Guid.NewGuid()),
			DocumentUri.FromLocalPath(Path.GetFullPath(filePath)),
			filePath,
			0,
			0,
			false,
			new StringTextSnapshot("canonical"),
			FileFormat,
			FileStamp.Missing);

	private sealed class TestViewHost : IEditorViewHost
	{
		public TrackingSession Session { get; } = new();

		public EditorSessionOpenResult Open(DocumentSnapshot snapshot, EditorSessionOptions options)
			=> EditorSessionOpenResult.Reused(Session);
	}

	private sealed class TrackingSession : IEditorSession
	{
		public int DisposeCount { get; private set; }

		public DocumentKey DocumentKey { get; } = new(Guid.NewGuid());

		public DocumentUri DocumentUri { get; } = DocumentUri.FromLocalPath(@"C:\Scripts\dirty.lua");

		public EditorSessionMode Mode => EditorSessionMode.Transient;

		public bool IsActive => DisposeCount == 0;

		public void Dispose() => DisposeCount++;
	}

	private sealed class TestDocumentBridge(DocumentSnapshot snapshot) : IDocumentViewCoordinator
	{
		private readonly DocumentSnapshot _snapshot = snapshot;

		public Task<DocumentViewCoordinatorOpenResult> OpenAsync(
			string? filePath,
			DocumentOpenOptions? options,
			CancellationToken cancellationToken = default)
			=> Task.FromResult(new DocumentViewCoordinatorOpenResult(
				DocumentViewCoordinatorOpenOutcome.AlreadyOpen,
				_snapshot));

		public IDocumentReader Documents => throw new NotSupportedException();

		public Task<DocumentViewCoordinatorOpenResult> OpenWithViewAsync(
			string? filePath,
			DocumentOpenOptions? options,
			IDocumentView view,
			CancellationToken cancellationToken = default)
			=> throw new NotSupportedException();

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