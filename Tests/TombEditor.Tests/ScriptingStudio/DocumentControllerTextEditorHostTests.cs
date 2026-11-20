#nullable enable

using System.IO;
using Nickelony.Toolkit.TextFiles;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Moq;
using TombIDE.ScriptingStudio.Controls;
using TombIDE.ScriptingStudio.Editors;
using TombIDE.ScriptingStudio.TextEditing;
using TombIDE.ScriptingStudio.Workspace;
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
public sealed class DocumentControllerTextEditorHostTests
{
	private static readonly TextFileFormat FileFormat = new(
		TextEncoding.Utf8,
		false,
		LineTerminatorStyle.Lf);

	[TestMethod]
	public void TryGetTextSnapshot_UnopenedFileUsesCanonicalBridgeSnapshot()
		=> StaTestHelper.RunInSta(() =>
		{
			const string filePath = "language.lua";
			var documentController = new Mock<IEditorDocumentController>();
			documentController
				.Setup(controller => controller.FindEditorsOfFile(filePath))
				.Returns(Array.Empty<IEditorControl>());

			DocumentSnapshot snapshot = CreateSnapshot(filePath, "canonical", 4);
			var documentManager = new TestDocumentBridge(snapshot);

			var host = new DocumentControllerTextEditorHost(
				documentController.Object,
				documentManager);
			ITextSnapshot? result = host.TryGetTextSnapshot(filePath);

			Assert.IsNotNull(result);
			Assert.AreEqual("canonical", result.GetText(0, result.TextLength));
			Assert.AreEqual(1, documentManager.OpenCount);
		});

	[TestMethod]
	public void TryGetTextSnapshot_OpenTextEditorCapturesEditorAndSkipsBridge()
		=> StaTestHelper.RunInSta(() =>
		{
			const string filePath = "script.lua";
			using var editor = new PlainTextEditor();
			editor.Document.Text = "live";

			var documentController = new Mock<IEditorDocumentController>();
			documentController
				.Setup(controller => controller.FindEditorsOfFile(filePath))
				.Returns(new IEditorControl[] { editor });
			var documentManager = new TestDocumentBridge(CreateSnapshot(filePath, "canonical", 4));
			var host = new DocumentControllerTextEditorHost(
				documentController.Object,
				documentManager);

			ITextSnapshot? result = host.TryGetTextSnapshot(filePath);

			Assert.IsNotNull(result);
			Assert.AreEqual("live", result.GetText(0, result.TextLength));
			Assert.AreEqual(0, documentManager.OpenCount);
		});

	private static DocumentSnapshot CreateSnapshot(
		string filePath,
		string content,
		long version)
		=> new(
			new DocumentKey(Guid.NewGuid()),
			DocumentUri.FromLocalPath(Path.GetFullPath(filePath)),
			filePath,
			version,
			version,
			false,
			new StringTextSnapshot(content),
			FileFormat,
			FileStamp.Missing);

	private sealed class TestDocumentBridge(DocumentSnapshot snapshot) : IDocumentViewCoordinator
	{
		private readonly DocumentSnapshot _snapshot = snapshot;

		public int OpenCount { get; private set; }

		public Task<DocumentViewCoordinatorOpenResult> OpenAsync(
			string? filePath,
			DocumentOpenOptions? options,
			CancellationToken cancellationToken = default)
		{
			OpenCount++;
			return Task.FromResult(new DocumentViewCoordinatorOpenResult(
				DocumentViewCoordinatorOpenOutcome.AlreadyOpen,
				_snapshot));
		}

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
