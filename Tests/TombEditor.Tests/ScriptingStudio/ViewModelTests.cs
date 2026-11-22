using Moq;
using Nickelony.CodeKit.Documents;
using Nickelony.CodeKit.Documents.FileSystem;
using Nickelony.CodeKit.Documents.Views;
using Nickelony.CodeKit.Documents.Views.Coordination;
using Nickelony.CodeKit.Text;
using Nickelony.Toolkit.LocalPaths;
using Nickelony.Toolkit.TextFiles;
using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using TombIDE.ScriptingStudio.ClassicScript;
using TombIDE.ScriptingStudio.DocumentOutline;
using TombIDE.ScriptingStudio.FileExplorer;
using TombIDE.ScriptingStudio.Shell;
using TombLib.WPF.Dialogs;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Tests.ScriptingStudio;

[TestClass]
public class ViewModelTests
{
    // ── ReferenceBrowserViewModel ──

    [TestMethod]
    public void ReferenceBrowserViewModel_WithNullMessageService_ThrowsArgumentNullException()
    {
        StaTestHelper.RunInSta(() =>
        {
            Assert.ThrowsException<ArgumentNullException>(() =>
                new ReferenceBrowserViewModel(
                    null!,
                    CreateLocalizationService()));
        });
    }

    [TestMethod]
    public void ReferenceBrowserViewModel_WithNullLocalizationService_ThrowsArgumentNullException()
    {
        StaTestHelper.RunInSta(() =>
        {
            Assert.ThrowsException<ArgumentNullException>(() =>
                new ReferenceBrowserViewModel(
                    CreateMessageService(),
                    null!));
        });
    }

    [TestMethod]
    public void ReferenceBrowserViewModel_WithValidDependencies_InitializesCategories()
    {
        StaTestHelper.RunInSta(() =>
        {
            var viewModel = new ReferenceBrowserViewModel(
                CreateMessageService(),
                CreateLocalizationService());

            Assert.IsNotNull(viewModel.Categories);
            Assert.IsTrue(viewModel.Categories.Count > 0);
            Assert.IsNotNull(viewModel.SelectedCategory);
        });
    }

    // ── DocumentOutlineViewModel ──

    [TestMethod]
    public void DocumentOutlineViewModel_WithNullLocalizationService_ThrowsArgumentNullException()
    {
        StaTestHelper.RunInSta(() =>
        {
            Assert.ThrowsException<ArgumentNullException>(() =>
                new DocumentOutlineViewModel(null!));
        });
    }

    [TestMethod]
    public void DocumentOutlineViewModel_WithValidDependencies_HasEmptyNodes()
    {
        StaTestHelper.RunInSta(() =>
        {
            var viewModel = new DocumentOutlineViewModel(
                CreateLocalizationService());

            Assert.IsNotNull(viewModel.Nodes);
            Assert.AreEqual(0, viewModel.Nodes.Count);
            Assert.IsTrue(viewModel.IsEmpty);
        });
    }

    // ── FileExplorerViewModel ──

    [TestMethod]
    public void FileExplorerViewModel_WithNullDialogService_ThrowsArgumentNullException()
    {
        StaTestHelper.RunInSta(() =>
        {
            Assert.ThrowsException<ArgumentNullException>(() =>
                new FileExplorerViewModel(
                    null!,
                    CreateMessageService(),
                    CreateLocalizationService(),
                    CreateDialogOwnerProvider()));
        });
    }

    [TestMethod]
    public void FileExplorerViewModel_WithNullMessageService_ThrowsArgumentNullException()
    {
        StaTestHelper.RunInSta(() =>
        {
            Assert.ThrowsException<ArgumentNullException>(() =>
                new FileExplorerViewModel(
                    CreateDialogService(),
                    null!,
                    CreateLocalizationService(),
                    CreateDialogOwnerProvider()));
        });
    }

    [TestMethod]
    public void FileExplorerViewModel_WithNullLocalizationService_ThrowsArgumentNullException()
    {
        StaTestHelper.RunInSta(() =>
        {
            Assert.ThrowsException<ArgumentNullException>(() =>
                new FileExplorerViewModel(
                    CreateDialogService(),
                    CreateMessageService(),
                    null!,
                    CreateDialogOwnerProvider()));
        });
    }

    [TestMethod]
    public void FileExplorerViewModel_WithNullDialogOwnerProvider_ThrowsArgumentNullException()
    {
        StaTestHelper.RunInSta(() =>
        {
            Assert.ThrowsException<ArgumentNullException>(() =>
                new FileExplorerViewModel(
                    CreateDialogService(),
                    CreateMessageService(),
                    CreateLocalizationService(),
                    null!));
        });
    }

    [TestMethod]
    public void FileExplorerViewModel_WithValidDependencies_HasEmptyRootNodes()
    {
        StaTestHelper.RunInSta(() =>
        {
            var viewModel = new FileExplorerViewModel(
                CreateDialogService(),
                CreateMessageService(),
                CreateLocalizationService(),
                CreateDialogOwnerProvider());

            Assert.IsNotNull(viewModel.RootNodes);
            Assert.AreEqual(0, viewModel.RootNodes.Count);
            Assert.IsTrue(viewModel.IsEmpty);
        });
    }

    [TestMethod]
    [TestCategory("TextEditorBaseModernization")]
    public void FileExplorerViewModel_DeleteDirectory_UsesWorkspaceBridge()
    {
        StaTestHelper.RunInSta(() =>
        {
            string rootPath = Path.Combine(Path.GetTempPath(), $"tomb-editor-{Guid.NewGuid():N}");
            Directory.CreateDirectory(rootPath);
            string directoryPath = Path.Combine(rootPath, "Folder");
            Directory.CreateDirectory(directoryPath);

            try
            {
                var messageService = new Mock<IMessageService>();
                messageService
                    .Setup(service => service.ShowConfirmation(
                        It.IsAny<string>(),
                        It.IsAny<string>(),
                        It.IsAny<bool?>(),
                        It.IsAny<bool>()))
                    .Returns(true);
                var manager = new RecordingDocumentBridge();

                using var viewModel = new FileExplorerViewModel(
                    new Mock<IDialogService>().Object,
                    messageService.Object,
                    CreateLocalizationService(),
                    CreateDialogOwnerProvider(),
                    manager)
                {
                    RootDirectoryPath = rootPath
                };
                viewModel.SelectedItem = viewModel.RootNodes[0].Children[0];

                viewModel.DeleteSelectedItemCommand.Execute(null);

                Assert.IsNotNull(manager.Request);
                Assert.AreEqual(directoryPath, manager.Request!.FolderPath);
                Assert.AreEqual(1, manager.DeleteDirectoryCount);
                Assert.IsTrue(Directory.Exists(directoryPath));
            }
            finally
            {
                if (Directory.Exists(rootPath))
                    Directory.Delete(rootPath, true);
            }
        });
    }

    [TestMethod]
    [TestCategory("TextEditorBaseModernization")]
    public void FileExplorerViewModel_DeleteDirtyFile_RecapturesAfterSavePrompt()
    {
        StaTestHelper.RunInSta(() =>
        {
            string rootPath = Path.Combine(Path.GetTempPath(), $"tomb-editor-{Guid.NewGuid():N}");
            Directory.CreateDirectory(rootPath);
            string filePath = Path.Combine(rootPath, "script.lua");
            File.WriteAllText(filePath, "disk");
            var snapshot = new DocumentSnapshot(
                new DocumentKey(Guid.NewGuid()),
                DocumentUri.FromLocalPath(Path.GetFullPath(filePath)),
                filePath,
                1,
                0,
                true,
                new StringTextSnapshot("logical"),
                new TextFileFormat(TextEncoding.Utf8, false, LineTerminatorStyle.Lf),
                new FileStamp(true, 4, DateTime.UnixEpoch, "disk"));

            try
            {
                var messageService = new Mock<IMessageService>();
                messageService
                    .Setup(service => service.ShowConfirmation(
                        It.IsAny<string>(),
                        It.IsAny<string>(),
                        It.IsAny<bool?>(),
                        It.IsAny<bool>()))
                    .Returns(true);
                messageService
                    .Setup(service => service.ShowConfirmation<DialogResult>(
                        It.IsAny<string>(),
                        It.IsAny<string>(),
                        DialogResult.Yes,
                        DialogResult.No,
                        DialogResult.Cancel,
                        DialogResult.Yes,
                        It.IsAny<bool>()))
                    .Returns(DialogResult.Yes);
                var manager = new RecordingDocumentBridge(snapshot);

                using var viewModel = new FileExplorerViewModel(
                    new Mock<IDialogService>().Object,
                    messageService.Object,
                    CreateLocalizationService(),
                    CreateDialogOwnerProvider(),
                    manager)
                {
                    RootDirectoryPath = rootPath
                };
                viewModel.SelectedItem = viewModel.RootNodes[0].Children[0];

                viewModel.DeleteSelectedItemCommand.Execute(null);

                Assert.AreEqual(3, manager.OpenCount);
                Assert.AreEqual(1, manager.CommitCount);
                Assert.AreEqual(1, manager.DeleteCount);
                Assert.IsNotNull(manager.DeleteRequest);
                Assert.AreEqual(2, manager.DeleteRequest!.Identity.Version);
            }
            finally
            {
                if (Directory.Exists(rootPath))
                    Directory.Delete(rootPath, true);
            }
        });
    }

    // ── Helpers ──

    private static IDialogService CreateDialogService()
        => new Mock<IDialogService>().Object;

    private static IMessageService CreateMessageService()
        => new Mock<IMessageService>().Object;

    private static ILocalizationService CreateLocalizationService()
    {
        var mock = new Mock<ILocalizationService>();
        mock.Setup(m => m[It.IsAny<string>()]).Returns((string key) => key);
        mock.Setup(m => m.Format(It.IsAny<string>(), It.IsAny<object[]>()))
            .Returns((string key, object[] args) => string.Format(key, args));
        mock.Setup(m => m.WithKeysFor(It.IsAny<INotifyPropertyChanged>())).Returns(mock.Object);
        return mock.Object;
    }

    private static IWin32DialogOwnerProvider CreateDialogOwnerProvider()
        => new Mock<IWin32DialogOwnerProvider>().Object;

    private sealed class RecordingDocumentBridge : IDocumentViewCoordinator
    {
        private DocumentSnapshot? _snapshot;

        public RecordingDocumentBridge(DocumentSnapshot? snapshot = null)
        {
            _snapshot = snapshot;
        }

        public DocumentFolderDeleteRequest? Request { get; private set; }

        public DocumentDeleteRequest? DeleteRequest { get; private set; }

        public int DeleteDirectoryCount { get; private set; }

        public int DeleteCount { get; private set; }

        public int OpenCount { get; private set; }

        public int CommitCount { get; private set; }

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

        public IDocumentReader Documents { get; } = new EmptyDocumentReader();

        public Task<DocumentViewCoordinatorOpenResult> OpenWithViewAsync(
            string? filePath,
            DocumentOpenOptions? options,
            IDocumentView view,
            CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public Task<DocumentViewCoordinatorDocumentResult<DocumentConflictResolutionResult>> ResolveExternalConflictAsync(
            DocumentConflictResolutionRequest request,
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
        {
            DeleteCount++;
            DeleteRequest = request;
            DocumentDeleteResult storeResult = new(
                DocumentDeleteOutcome.Deleted,
                request.Identity,
                _snapshot);
            return Task.FromResult(DocumentViewCoordinatorDocumentResult<DocumentDeleteResult>.FromStore(storeResult, DocumentViewSynchronizationResult.Synchronized));
        }

        public Task<DocumentViewCoordinatorFolderResult<DocumentFolderRenameResult>> RenameFolderAsync(
            DocumentFolderRenameRequest request,
            CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public Task<DocumentViewCoordinatorFolderResult<DocumentFolderDeleteResult>> DeleteFolderAsync(
            DocumentFolderDeleteRequest request,
            CancellationToken cancellationToken = default)
        {
            DeleteDirectoryCount++;
            Request = request;
            DocumentFolderDeleteResult storeResult = new(
                DocumentFolderDeleteOutcome.Deleted,
                request.FolderPath,
                []);
            return Task.FromResult(DocumentViewCoordinatorFolderResult<DocumentFolderDeleteResult>.FromStore(storeResult, DocumentViewSynchronizationResult.Synchronized));
        }

        public Task<DocumentViewCoordinatorDocumentResult<DocumentCommitResult>> CommitAsync(
            DocumentCommitRequest request,
            CancellationToken cancellationToken = default)
        {
            CommitCount++;
            if (_snapshot is not null)
                _snapshot = _snapshot with
                {
                    Version = _snapshot.Version + 1,
                    PersistedVersion = _snapshot.Version + 1,
                    IsDirty = false
                };

            DocumentCommitResult storeResult = new(
                DocumentCommitOutcome.Committed,
                request.Identity,
                _snapshot);
            return Task.FromResult(DocumentViewCoordinatorDocumentResult<DocumentCommitResult>.FromStore(storeResult, DocumentViewSynchronizationResult.Synchronized));
        }

        public Task<DocumentViewCoordinatorDocumentResult<DocumentReloadResult>> ReloadAsync(
            DocumentReloadRequest request,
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

        public void DetachView(IDocumentView view)
            => throw new NotSupportedException();

        public Task StopAsync()
            => throw new NotSupportedException();

        public ValueTask DisposeAsync()
            => ValueTask.CompletedTask;

        private sealed class EmptyDocumentReader : IDocumentReader
        {
            public DocumentStoreOptions Options => DocumentStoreOptions.Default;

            public Task<DocumentOpenResult> OpenAsync(
                string? filePath,
                DocumentOpenOptions? options,
                CancellationToken cancellationToken = default)
                => throw new NotSupportedException();

            public IReadOnlyList<DocumentSnapshot> GetSnapshots()
                => [];

            public IReadOnlyList<DocumentSnapshot> GetSnapshotsUnderFolder(string? directoryPath)
                => [];

            public bool TryGetSnapshot(DocumentUri? documentUri, [NotNullWhen(true)] out DocumentSnapshot? snapshot)
            {
                snapshot = null;
                return false;
            }
        }
    }
}
