#nullable enable

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Moq;
using TombIDE.ScriptingStudio.Controls;
using TombIDE.ScriptingStudio.Editors;
using TombIDE.ScriptingStudio.TextEditing;
using TombIDE.ScriptingStudio.Workspace;
using Nickelony.IDEKit.Core.Text;
using Nickelony.IDEKit.Workspace.Documents;
using Nickelony.IDEKit.Workspace.FileSystem;
using Nickelony.IDEKit.Workspace.Views;
using Nickelony.IDEKit.Workspace.Views.Coordination;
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

			WorkspaceDocumentSnapshot snapshot = CreateSnapshot(filePath, "canonical", 4);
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

	private static WorkspaceDocumentSnapshot CreateSnapshot(
		string filePath,
		string content,
		long version)
		=> new(
			new WorkspaceDocumentKey(Guid.NewGuid()),
			filePath,
			filePath,
			version,
			version,
			false,
			new StringTextSnapshot(content, filePath),
			FileFormat,
			FileStamp.Missing);

	private sealed class TestDocumentBridge(WorkspaceDocumentSnapshot snapshot) : IWorkspaceViewCoordinator
	{
		private readonly WorkspaceDocumentSnapshot _snapshot = snapshot;

		public int OpenCount { get; private set; }

		public Task<WorkspaceViewCoordinatorOpenResult> OpenAsync(
			string? filePath,
			WorkspaceDocumentOpenOptions options,
			CancellationToken cancellationToken = default)
		{
			OpenCount++;
			return Task.FromResult(new WorkspaceViewCoordinatorOpenResult(
				WorkspaceViewCoordinatorOpenOutcome.AlreadyOpen,
				_snapshot));
		}

		public IWorkspaceDocumentReader Documents => throw new NotSupportedException();

		public Task<WorkspaceViewCoordinatorOpenResult> OpenWithViewAsync(
			string? filePath,
			WorkspaceDocumentOpenOptions options,
			IWorkspaceDocumentView view,
			CancellationToken cancellationToken = default)
			=> throw new NotSupportedException();

		public Task<WorkspaceViewCoordinatorDocumentResult<WorkspaceDocumentMutationResult>> ReplaceAsync(WorkspaceDocumentReplaceRequest request, CancellationToken cancellationToken = default)
			=> throw new NotSupportedException();

		public Task<WorkspaceViewCoordinatorUnblockedResult<WorkspaceDocumentMutationResult>> DiscardAsync(WorkspaceDocumentDiscardRequest request, CancellationToken cancellationToken = default)
			=> throw new NotSupportedException();

		public Task<WorkspaceViewCoordinatorUnblockedResult<WorkspaceDocumentRenameResult>> RenameAsync(
			WorkspaceDocumentRenameRequest request,
			CancellationToken cancellationToken = default)
			=> throw new NotSupportedException();

		public Task<WorkspaceViewCoordinatorUnblockedResult<WorkspaceDocumentSaveAsResult>> SaveAsAsync(
			WorkspaceDocumentSaveAsRequest request,
			CancellationToken cancellationToken = default)
			=> throw new NotSupportedException();

		public Task<WorkspaceViewCoordinatorDocumentResult<WorkspaceDocumentDeleteResult>> DeleteAsync(
			WorkspaceDocumentDeleteRequest request,
			CancellationToken cancellationToken = default)
			=> throw new NotSupportedException();

		public Task<WorkspaceViewCoordinatorDirectoryResult<WorkspaceDocumentDirectoryRenameResult>> RenameDirectoryAsync(
			WorkspaceDocumentDirectoryRenameRequest request,
			CancellationToken cancellationToken = default)
			=> throw new NotSupportedException();

		public Task<WorkspaceViewCoordinatorDirectoryResult<WorkspaceDocumentDirectoryDeleteResult>> DeleteDirectoryAsync(
			WorkspaceDocumentDirectoryDeleteRequest request,
			CancellationToken cancellationToken = default)
			=> throw new NotSupportedException();

		public Task<WorkspaceViewCoordinatorDocumentResult<WorkspaceDocumentCommitResult>> CommitAsync(
			WorkspaceDocumentCommitRequest request,
			CancellationToken cancellationToken = default)
			=> throw new NotSupportedException();

		public Task<WorkspaceViewCoordinatorDocumentResult<WorkspaceDocumentReloadResult>> ReloadAsync(
			WorkspaceDocumentReloadRequest request,
			CancellationToken cancellationToken = default)
			=> throw new NotSupportedException();

		public Task<WorkspaceViewCoordinatorDocumentResult<WorkspaceDocumentConflictResolutionResult>> ResolveExternalConflictAsync(
			WorkspaceDocumentConflictResolutionRequest request,
			CancellationToken cancellationToken = default)
			=> throw new NotSupportedException();

		public Task<WorkspaceViewCoordinatorPublicationResult> PublishPendingEditsAsync(string documentId, CancellationToken cancellationToken = default)
			=> Task.FromResult(new WorkspaceViewCoordinatorPublicationResult(WorkspaceDocumentViewSynchronizationResult.Synchronized));

		public event EventHandler<AttachedDocumentChangedEventArgs>? AttachedDocumentChanged { add { } remove { } }

		public IReadOnlyList<WorkspaceDocumentSnapshot> AttachedDocuments => [];

		public void DetachView(IWorkspaceDocumentView view) { }

		public Task StopAsync() => Task.CompletedTask;

		public ValueTask DisposeAsync() => ValueTask.CompletedTask;
	}
}
