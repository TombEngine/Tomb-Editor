#nullable enable

using Microsoft.Extensions.DependencyInjection;
using Nickelony.CodeKit.Documents.Failures;
using Nickelony.Toolkit.TextFiles;
using System.Diagnostics.CodeAnalysis;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.ScriptingStudio.Composition;
using TombIDE.ScriptingStudio.Workspace;
using Nickelony.CodeKit.Text.Editing;
using Nickelony.Toolkit.LocalPaths;
using Nickelony.CodeKit.Text;
using Nickelony.CodeKit.Documents;
using Nickelony.CodeKit.Documents.FileSystem;
using Nickelony.CodeKit.Documents.Views;
using Nickelony.CodeKit.Documents.Views.Coordination;
using TombIDE.Shared.Messaging;

namespace TombEditor.Tests.ScriptingStudio;

[TestClass]
[TestCategory("TextEditorBaseModernization")]
public sealed class WorkspaceDocumentManagerTests
{
	private static readonly TextFileFormat DefaultFormat = new(
		TextEncoding.Utf8,
		false,
		LineTerminatorStyle.Lf);

	private static readonly DocumentOpenOptions OpenOptions = new()
	{
		NoBomEncodings = [TextEncoding.Utf8],
		NewFileFormat = DefaultFormat
	};

	// The preview.36 store rejects relative paths: document identity is an absolute path, so the
	// tests derive theirs from a stable per-run temp root.
	private static readonly string s_testRoot = Path.Combine(
		Path.GetTempPath(),
		$"tomb-workspace-manager-tests-{Guid.NewGuid():N}");

	private static string TestPath(params string[] segments) => Path.Combine([s_testRoot, .. segments]);

	[TestMethod]
	public async Task OpenWithView_OpensUnloadedViewBeforeRegistration()
	{
		var fileSystem = new TestFileSystem("initial");
		await using var store = new DocumentStore(fileSystem);
		await using var manager = new DocumentViewCoordinator(store, InlineUiDispatcher.Instance);
		var view = new TestView("text");

		DocumentViewCoordinatorOpenResult result = await manager.OpenWithViewAsync(
			TestPath("script.lua"),
			OpenOptions,
			view);

		Assert.AreEqual(DocumentViewCoordinatorOpenOutcome.Opened, result.Outcome);
		Assert.IsTrue(view.WasUnloadedWhenAttached);
		Assert.AreEqual(1, view.OpenCount);
		Assert.AreEqual(1, view.PublishSubscriberCount);
		Assert.AreEqual(1, fileSystem.ReadCount);
	}

	[TestMethod]
	public async Task OpenWithView_RejectsLoadedPendingAndAlreadyRegisteredViews()
	{
		var fileSystem = new TestFileSystem("initial");
		await using var store = new DocumentStore(fileSystem);
		await using var manager = new DocumentViewCoordinator(store, InlineUiDispatcher.Instance);

		var pendingView = new TestView("pending") { HasPendingEdits = true };
		DocumentViewCoordinatorOpenResult pending = await manager.OpenWithViewAsync(
			TestPath("pending.lua"),
			OpenOptions,
			pendingView);

		var loadedView = new TestView("loaded")
		{
			InitialDocumentKey = new DocumentKey(Guid.NewGuid())
		};
		DocumentViewCoordinatorOpenResult loaded = await manager.OpenWithViewAsync(
			TestPath("loaded.lua"),
			OpenOptions,
			loadedView);

		var attachedView = new TestView("attached");
		DocumentViewCoordinatorOpenResult attached = await manager.OpenWithViewAsync(
			TestPath("attached.lua"),
			OpenOptions,
			attachedView);
		DocumentViewCoordinatorOpenResult duplicate = await manager.OpenWithViewAsync(
			TestPath("attached.lua"),
			OpenOptions,
			attachedView);

		Assert.AreEqual(DocumentViewCoordinatorOpenOutcome.ViewUnavailable, pending.Outcome);
		Assert.AreEqual(DocumentViewCoordinatorOpenOutcome.ViewUnavailable, loaded.Outcome);
		Assert.AreEqual(DocumentViewCoordinatorOpenOutcome.Opened, attached.Outcome);
		Assert.AreEqual(DocumentViewCoordinatorOpenOutcome.AlreadyOpen, duplicate.Outcome);
		Assert.AreEqual(1, fileSystem.ReadCount);
		Assert.AreEqual(0, pendingView.OpenCount);
		Assert.AreEqual(0, loadedView.OpenCount);
		Assert.AreEqual(1, attachedView.OpenCount);
	}

	[TestMethod]
	public async Task FailedOpen_ClosesPartialViewAndDoesNotRegisterIt()
	{
		var fileSystem = new TestFileSystem("initial");
		await using var store = new DocumentStore(fileSystem);
		await using var manager = new DocumentViewCoordinator(store, InlineUiDispatcher.Instance);
		var view = new TestView("failed")
		{
			AttachStatus = DocumentViewOpenOutcome.Unavailable
		};

		DocumentViewCoordinatorOpenResult result = await manager.OpenWithViewAsync(
			TestPath("failed.lua"),
			OpenOptions,
			view);

		Assert.AreEqual(DocumentViewCoordinatorOpenOutcome.ViewRejected, result.Outcome);
		Assert.AreEqual(1, view.DetachCount);
		Assert.AreEqual(0, view.PublishSubscriberCount);
	}

	[TestMethod]
	public async Task Replace_AcknowledgesSourceBeforePeerAndRecoversFailedPeer()
	{
		var fileSystem = new TestFileSystem("initial");
		await using var store = new DocumentStore(fileSystem);
		var actions = new List<string>();
		await using var manager = new DocumentViewCoordinator(store, InlineUiDispatcher.Instance);
		var source = new TestView("source", actions);
		var peer = new TestView("peer", actions) { ThrowOnRefresh = true };

		DocumentSnapshot initial = (await manager.OpenWithViewAsync(
			TestPath("script.lua"),
			OpenOptions,
			source)).Snapshot!;
		await manager.OpenWithViewAsync(TestPath("script.lua"), OpenOptions, peer);

		source.RaiseApply(new DocumentReplaceRequest(
			new(initial.DocumentKey, initial.DocumentUri, initial.Version),
			"changed",
			initial.FileFormat));

		Assert.AreEqual("source.ack", actions[0]);
		Assert.AreEqual("peer.refresh", actions[1]);

		DocumentSnapshot changed = GetSnapshot(store, initial.DocumentUri);
		DocumentViewCoordinatorDocumentResult<DocumentCommitResult> retried = await manager.CommitAsync(new DocumentCommitRequest(
			new(changed.DocumentKey, changed.DocumentUri, changed.Version),
			changed.OnDiskStamp));

		// A commit is not blocked by a peer whose only outstanding state is a prior synchronization
		// failure: the write proceeds and the post-commit refresh retries the failed peer.
		Assert.IsNotNull(retried.StoreResult);
		Assert.AreEqual(DocumentCommitOutcome.Committed, retried.StoreResult?.Outcome);
		Assert.AreEqual(DocumentViewSynchronizationOutcome.Unsynchronized, retried.ViewSynchronization.Outcome);
		CollectionAssert.AreEqual(new[] { "peer" }, retried.ViewSynchronization.Issues.Select(issue => issue.ViewId).ToArray());
		Assert.IsTrue(fileSystem.ReplacementStarted.Task.IsCompleted, "The retried commit did not write to disk.");

		peer.ThrowOnRefresh = false;
		DocumentSnapshot afterCommit = retried.StoreResult?.Snapshot!;
		DocumentViewCoordinatorDocumentResult<DocumentMutationResult> refreshed = await manager.ReplaceAsync(new DocumentReplaceRequest(
			new(afterCommit.DocumentKey, afterCommit.DocumentUri, afterCommit.Version),
			"changed again",
			afterCommit.FileFormat));

		Assert.AreEqual(DocumentMutationOutcome.Changed, refreshed.StoreResult?.Outcome);
		DocumentSnapshot current = refreshed.StoreResult?.Snapshot!;
		DocumentViewCoordinatorDocumentResult<DocumentCommitResult> committed = await manager.CommitAsync(new DocumentCommitRequest(
			new(current.DocumentKey, current.DocumentUri, current.Version),
			current.OnDiskStamp));

		Assert.AreEqual(DocumentCommitOutcome.Committed, committed.StoreResult?.Outcome);
		Assert.AreEqual(DocumentViewSynchronizationOutcome.Synchronized, committed.ViewSynchronization.Outcome);

		// The peer failed once on apply and once on the commit retry; the second replace's refresh recovered it,
		// and the final commit refreshes it again so that its dirty state clears.
		Assert.AreEqual(4, peer.RefreshCount);
	}

	[TestMethod]
	public async Task ThrowingAcknowledgement_IsRecoveredByCommitRefresh()
	{
		var fileSystem = new TestFileSystem("initial");
		await using var store = new DocumentStore(fileSystem);
		await using var manager = new DocumentViewCoordinator(store, InlineUiDispatcher.Instance);
		var source = new TestView("source") { ThrowOnAcknowledge = true };
		var peer = new TestView("peer");

		DocumentSnapshot initial = (await manager.OpenWithViewAsync(
			TestPath("script.lua"),
			OpenOptions,
			source)).Snapshot!;
		await manager.OpenWithViewAsync(TestPath("script.lua"), OpenOptions, peer);

		source.RaiseApply(new DocumentReplaceRequest(
			new(initial.DocumentKey, initial.DocumentUri, initial.Version),
			"changed",
			initial.FileFormat));

		DocumentSnapshot changed = GetSnapshot(store, initial.DocumentUri);
		DocumentViewCoordinatorDocumentResult<DocumentCommitResult> commit = await manager.CommitAsync(new DocumentCommitRequest(
			new(changed.DocumentKey, changed.DocumentUri, changed.Version),
			changed.OnDiskStamp));

		// A throwing acknowledgement marks the source view as unsynchronized instead of blocking the
		// commit; the post-commit refresh retries the view and clears the state.
		Assert.IsNotNull(commit.StoreResult);
		Assert.AreEqual(DocumentCommitOutcome.Committed, commit.StoreResult?.Outcome);
		Assert.AreEqual(DocumentViewSynchronizationOutcome.Synchronized, commit.ViewSynchronization.Outcome);
		Assert.IsTrue(fileSystem.ReplacementStarted.Task.IsCompleted, "The commit did not write to disk.");
		source.ThrowOnAcknowledge = false;
		DocumentSnapshot afterCommit = commit.StoreResult?.Snapshot!;
		DocumentViewCoordinatorDocumentResult<DocumentMutationResult> refreshed = await manager.ReplaceAsync(new DocumentReplaceRequest(
			new(afterCommit.DocumentKey, afterCommit.DocumentUri, afterCommit.Version),
			"changed again",
			afterCommit.FileFormat));
		DocumentSnapshot current = refreshed.StoreResult?.Snapshot!;
		DocumentViewCoordinatorDocumentResult<DocumentCommitResult> committed = await manager.CommitAsync(new DocumentCommitRequest(
			new(current.DocumentKey, current.DocumentUri, current.Version),
			current.OnDiskStamp));

		Assert.AreEqual(DocumentCommitOutcome.Committed, committed.StoreResult?.Outcome);
	}

	[TestMethod]
	public async Task Commit_PostflightReportsViewThatBecomesPendingDuringWrite()
	{
		var fileSystem = new TestFileSystem("initial");
		var pendingReplacement = new TaskCompletionSource<FileReplacementResult>(TaskCreationOptions.RunContinuationsAsynchronously);
		fileSystem.PendingReplacement = pendingReplacement.Task;
		await using var store = new DocumentStore(fileSystem);
		await using var manager = new DocumentViewCoordinator(store, InlineUiDispatcher.Instance);
		var source = new TestView("source");
		var peer = new TestView("peer");

		DocumentSnapshot initial = (await manager.OpenWithViewAsync(
			TestPath("script.lua"),
			OpenOptions,
			source)).Snapshot!;
		await manager.OpenWithViewAsync(TestPath("script.lua"), OpenOptions, peer);
		source.RaiseApply(new DocumentReplaceRequest(
			new(initial.DocumentKey, initial.DocumentUri, initial.Version),
			"changed",
			initial.FileFormat));

		DocumentSnapshot changed = GetSnapshot(store, initial.DocumentUri);
		Task<DocumentViewCoordinatorDocumentResult<DocumentCommitResult>> commit = manager.CommitAsync(new DocumentCommitRequest(
			new(changed.DocumentKey, changed.DocumentUri, changed.Version),
			changed.OnDiskStamp));
		await fileSystem.ReplacementStarted.Task;
		peer.HasPendingEdits = true;
		pendingReplacement.SetResult(new FileReplacementResult(
			FileReplacementOutcome.Replaced,
			new FileStamp(true, 7, DateTime.UnixEpoch.AddMinutes(1), "committed")));

		DocumentViewCoordinatorDocumentResult<DocumentCommitResult> result = await commit;

		Assert.AreEqual(DocumentCommitOutcome.Committed, result.StoreResult?.Outcome);
		Assert.AreEqual(DocumentViewSynchronizationOutcome.Unsynchronized, result.ViewSynchronization.Outcome);
		CollectionAssert.AreEqual(new[] { "peer" }, result.ViewSynchronization.Issues.Select(issue => issue.ViewId).ToArray());
	}

	[TestMethod]
	public async Task ResolveConflict_UseDiskReportsViewThatBecomesPendingDuringRead()
	{
		var fileSystem = new TestFileSystem("initial");
		var pendingRead = new TaskCompletionSource<FileReadResult>(TaskCreationOptions.RunContinuationsAsynchronously);
		await using var store = new DocumentStore(fileSystem);
		await using var manager = new DocumentViewCoordinator(store, InlineUiDispatcher.Instance);
		var source = new TestView("source");
		var peer = new TestView("peer");

		DocumentSnapshot initial = (await manager.OpenWithViewAsync(TestPath("script.lua"), OpenOptions, source)).Snapshot!;
		await manager.OpenWithViewAsync(TestPath("script.lua"), OpenOptions, peer);
		fileSystem.ResetReadStarted();
		fileSystem.PendingRead = pendingRead.Task;
		source.RaiseApply(new DocumentReplaceRequest(
			new(initial.DocumentKey, initial.DocumentUri, initial.Version),
			"changed",
			initial.FileFormat));
		DocumentSnapshot changed = GetSnapshot(store, initial.DocumentUri);
		Task<DocumentViewCoordinatorDocumentResult<DocumentConflictResolutionResult>> resolution = manager.ResolveExternalConflictAsync(
			new DocumentConflictResolutionRequest(
				new(changed.DocumentKey, changed.DocumentUri, changed.Version),
				initial.OnDiskStamp,
				DocumentConflictResolutionMode.ResolveWithDisk));
		await fileSystem.ReadStarted.Task;
		peer.HasPendingEdits = true;
		pendingRead.SetResult(FileReadResult.FromContent("disk", DefaultFormat, initial.OnDiskStamp));

		DocumentViewCoordinatorDocumentResult<DocumentConflictResolutionResult> result = await resolution;

		Assert.AreEqual(DocumentConflictResolutionOutcome.ResolvedWithDisk, result.StoreResult?.Outcome);
		Assert.AreEqual(DocumentViewSynchronizationOutcome.Unsynchronized, result.ViewSynchronization.Outcome);
		CollectionAssert.AreEqual(new[] { "peer" }, result.ViewSynchronization.Issues.Select(issue => issue.ViewId).ToArray());
	}

	[TestMethod]
	public async Task ResolveConflict_UseLogicalReportsViewThatBecomesPendingDuringWrite()
	{
		var fileSystem = new TestFileSystem("initial");
		var pendingReplacement = new TaskCompletionSource<FileReplacementResult>(TaskCreationOptions.RunContinuationsAsynchronously);
		fileSystem.PendingReplacement = pendingReplacement.Task;
		await using var store = new DocumentStore(fileSystem);
		await using var manager = new DocumentViewCoordinator(store, InlineUiDispatcher.Instance);
		var source = new TestView("source");
		var peer = new TestView("peer");

		DocumentSnapshot initial = (await manager.OpenWithViewAsync(TestPath("script.lua"), OpenOptions, source)).Snapshot!;
		await manager.OpenWithViewAsync(TestPath("script.lua"), OpenOptions, peer);
		source.RaiseApply(new DocumentReplaceRequest(
			new(initial.DocumentKey, initial.DocumentUri, initial.Version),
			"changed",
			initial.FileFormat));
		DocumentSnapshot changed = GetSnapshot(store, initial.DocumentUri);
		Task<DocumentViewCoordinatorDocumentResult<DocumentConflictResolutionResult>> resolution = manager.ResolveExternalConflictAsync(
			new DocumentConflictResolutionRequest(
				new(changed.DocumentKey, changed.DocumentUri, changed.Version),
				new FileStamp(true, 8, DateTime.UnixEpoch.AddMinutes(1), "external"),
				DocumentConflictResolutionMode.ResolveWithLogical));
		await fileSystem.ReplacementStarted.Task;
		peer.HasPendingEdits = true;
		pendingReplacement.SetResult(new FileReplacementResult(
			FileReplacementOutcome.Replaced,
			new FileStamp(true, 7, DateTime.UnixEpoch.AddMinutes(1), "committed")));

		DocumentViewCoordinatorDocumentResult<DocumentConflictResolutionResult> result = await resolution;

		Assert.AreEqual(DocumentConflictResolutionOutcome.ResolvedWithLogical, result.StoreResult?.Outcome);
		Assert.AreEqual(DocumentViewSynchronizationOutcome.Unsynchronized, result.ViewSynchronization.Outcome);
		CollectionAssert.AreEqual(new[] { "peer" }, result.ViewSynchronization.Issues.Select(issue => issue.ViewId).ToArray());
	}

	[TestMethod]
	public async Task Delete_BlocksViewsUntilStoreDeletionThenClosesThem()
	{
		var fileSystem = new TestFileSystem("initial");
		var pendingDelete = new TaskCompletionSource<FileDeleteResult>(TaskCreationOptions.RunContinuationsAsynchronously);
		fileSystem.PendingDelete = pendingDelete.Task;
		await using var store = new DocumentStore(fileSystem);
		await using var manager = new DocumentViewCoordinator(store, InlineUiDispatcher.Instance);
		var first = new TestView("first");
		var second = new TestView("second");

		DocumentSnapshot initial = (await manager.OpenWithViewAsync(TestPath("script.lua"), OpenOptions, first)).Snapshot!;
		await manager.OpenWithViewAsync(TestPath("script.lua"), OpenOptions, second);
		Task<DocumentViewCoordinatorDocumentResult<DocumentDeleteResult>> delete = manager.DeleteAsync(new DocumentDeleteRequest(
			new(initial.DocumentKey, initial.DocumentUri, initial.Version),
			initial.OnDiskStamp));
		await fileSystem.DeleteStarted.Task;

		Assert.IsTrue(first.DeleteBarrierActive);
		Assert.IsTrue(second.DeleteBarrierActive);
		pendingDelete.SetResult(new FileDeleteResult(FileDeleteOutcome.Deleted));

		DocumentViewCoordinatorDocumentResult<DocumentDeleteResult> result = await delete;

		Assert.AreEqual(DocumentDeleteOutcome.Deleted, result.StoreResult?.Outcome);
		Assert.AreEqual(1, first.DetachCount);
		Assert.AreEqual(1, second.DetachCount);
		Assert.IsFalse(first.DeleteBarrierActive);
		Assert.IsFalse(second.DeleteBarrierActive);
	}

	[TestMethod]
	public async Task RenameDirectory_RekeysRetainedDescendantAndAcknowledgesView()
	{
		var fileSystem = new TestFileSystem("initial");
		await using var store = new DocumentStore(fileSystem);
		await using var manager = new DocumentViewCoordinator(store, InlineUiDispatcher.Instance);
		var view = new TestView("text");
		DocumentSnapshot initial = (await manager.OpenWithViewAsync(
			TestPath("folder", "one.lua"),
			OpenOptions,
			view)).Snapshot!;

		DocumentViewCoordinatorFolderResult<DocumentFolderRenameResult> result = await manager.RenameFolderAsync(
			new DocumentFolderRenameRequest(
				TestPath("folder"),
				TestPath("moved")));

		Assert.AreEqual(DocumentFolderRenameOutcome.Renamed, result.StoreResult?.Outcome);
		DocumentSnapshot renamed = result.StoreResult!.Snapshots[0];
		Assert.AreEqual(DocumentUri.FromLocalPath(TestPath("moved", "one.lua")), renamed.DocumentUri);
		Assert.AreEqual(renamed.DocumentUri, view.DocumentUri);
		Assert.AreEqual(renamed.DocumentKey, view.DocumentKey);
		Assert.IsFalse(store.TryGetSnapshot(initial.DocumentUri, out _));
		Assert.IsTrue(store.TryGetSnapshot(renamed.DocumentUri, out _));
	}

	[TestMethod]
	public async Task RenameDirectory_AcknowledgementFailureKeepsStoreIdentityAndReportsView()
	{
		var fileSystem = new TestFileSystem("initial");
		await using var store = new DocumentStore(fileSystem);
		await using var manager = new DocumentViewCoordinator(store, InlineUiDispatcher.Instance);
		var view = new TestView("text") { ThrowOnIdentityAcknowledge = true };
		DocumentSnapshot initial = (await manager.OpenWithViewAsync(
			TestPath("folder", "one.lua"),
			OpenOptions,
			view)).Snapshot!;

		DocumentViewCoordinatorFolderResult<DocumentFolderRenameResult> result = await manager.RenameFolderAsync(
			new DocumentFolderRenameRequest(
				TestPath("folder"),
				TestPath("moved")));

		Assert.AreEqual(DocumentFolderRenameOutcome.Renamed, result.StoreResult?.Outcome);
		Assert.AreEqual(DocumentViewSynchronizationOutcome.Unsynchronized, result.ViewSynchronization.Outcome);
		CollectionAssert.AreEqual(new[] { "text" }, result.ViewSynchronization.Issues.Select(issue => issue.ViewId).ToArray());
		DocumentSnapshot renamed = result.StoreResult!.Snapshots[0];
		Assert.IsFalse(store.TryGetSnapshot(initial.DocumentUri, out _));
		Assert.IsTrue(store.TryGetSnapshot(renamed.DocumentUri, out _));
	}

	[TestMethod]
	public async Task Rename_AcknowledgesOpenedViewAndPreservesKey()
	{
		var fileSystem = new TestFileSystem("initial");
		await using var store = new DocumentStore(fileSystem);
		await using var manager = new DocumentViewCoordinator(store, InlineUiDispatcher.Instance);
		var view = new TestView("text");
		DocumentSnapshot initial = (await manager.OpenWithViewAsync(TestPath("script.lua"), OpenOptions, view)).Snapshot!;

		DocumentViewCoordinatorUnblockedResult<DocumentRenameResult> result = await manager.RenameAsync(new DocumentRenameRequest(
			new(initial.DocumentKey, initial.DocumentUri, initial.Version),
			initial.OnDiskStamp,
			TestPath("renamed.lua")));

		Assert.AreEqual(DocumentRenameOutcome.Renamed, result.StoreResult?.Outcome);
		Assert.AreEqual(initial.DocumentKey, result.StoreResult?.Snapshot!.DocumentKey);
		Assert.AreEqual(result.StoreResult?.Snapshot!.DocumentUri, view.DocumentUri);
		Assert.AreEqual(result.StoreResult?.Snapshot!.DocumentKey, view.DocumentKey);
	}

	[TestMethod]
	public async Task SaveAs_AcknowledgesOpenedViewAndPreservesKey()
	{
		var fileSystem = new TestFileSystem("initial");
		await using var store = new DocumentStore(fileSystem);
		await using var manager = new DocumentViewCoordinator(store, InlineUiDispatcher.Instance);
		var view = new TestView("text");
		DocumentSnapshot initial = (await manager.OpenWithViewAsync(TestPath("script.lua"), OpenOptions, view)).Snapshot!;
		fileSystem.CapturedStamps.Enqueue(initial.OnDiskStamp);
		fileSystem.CapturedStamps.Enqueue(FileStamp.Missing);

		DocumentViewCoordinatorUnblockedResult<DocumentSaveAsResult> result = await manager.SaveAsAsync(new DocumentSaveAsRequest(
			new(initial.DocumentKey, initial.DocumentUri, initial.Version),
			initial.OnDiskStamp,
			TestPath("saved-as.lua")));

		Assert.AreEqual(DocumentSaveAsOutcome.SavedAs, result.StoreResult?.Outcome);
		Assert.AreEqual(initial.DocumentKey, result.StoreResult?.Snapshot!.DocumentKey);
		Assert.AreEqual(result.StoreResult?.Snapshot!.DocumentUri, view.DocumentUri);
		Assert.AreEqual(result.StoreResult?.Snapshot!.DocumentKey, view.DocumentKey);
	}

	[TestMethod]
	public async Task StopAsync_DetachesOnceRejectsNewWorkAndPreventsLatePublication()
	{
		var fileSystem = new TestFileSystem("initial");
		await using var store = new DocumentStore(fileSystem);
		var view = new TestView("text");
		var manager = new DocumentViewCoordinator(store, InlineUiDispatcher.Instance);
		DocumentSnapshot snapshot = (await manager.OpenWithViewAsync(
			TestPath("script.lua"),
			OpenOptions,
			view)).Snapshot!;

		Task firstStop = manager.StopAsync();
		Task secondStop = manager.StopAsync();
		await firstStop;
		await secondStop;
		view.RaiseApply(new DocumentReplaceRequest(
			new(snapshot.DocumentKey, snapshot.DocumentUri, snapshot.Version),
			"late",
			snapshot.FileFormat));

		Assert.AreSame(firstStop, secondStop);
		Assert.AreEqual(1, view.DetachCount);
		Assert.AreEqual(0, view.PublishSubscriberCount);
		await Assert.ThrowsExceptionAsync<ObjectDisposedException>(() => manager.OpenAsync(
			TestPath("after-stop.lua"),
			OpenOptions));
		await manager.DisposeAsync();
	}

	[TestMethod]
	public async Task Composition_UsesOneScopedStoreAndDisposesViewBeforeStoreOnce()
	{
		var disposalOrder = new List<string>();
		var trackedStore = new TrackingStore(disposalOrder);
		var services = new ServiceCollection();
		services.AddScriptingStudioHostComposition();
		services.AddScoped<IUiDispatcherService>(_ => new ImmediateUiDispatcher());
		services.AddScoped<IDocumentStore>(_ => trackedStore);

		using ServiceProvider serviceProvider = services.BuildServiceProvider();
		AsyncServiceScope scope = serviceProvider.CreateAsyncScope();
		IDocumentViewCoordinator firstBridge = scope.ServiceProvider.GetRequiredService<IDocumentViewCoordinator>();
		IDocumentViewCoordinator secondBridge = scope.ServiceProvider.GetRequiredService<IDocumentViewCoordinator>();
		IDocumentStore firstStore = scope.ServiceProvider.GetRequiredService<IDocumentStore>();
		IDocumentStore secondStore = scope.ServiceProvider.GetRequiredService<IDocumentStore>();
		var view = new TestView("composition", disposalOrder);

		await firstBridge.OpenWithViewAsync(TestPath("composition.lua"), OpenOptions, view);
		Assert.AreSame(firstBridge, secondBridge);
		Assert.AreSame(firstStore, secondStore);
		Assert.AreSame(trackedStore, firstStore);

		await scope.DisposeAsync();
		await scope.DisposeAsync();

		CollectionAssert.AreEqual(new[] { "view.detach", "store.dispose" }, disposalOrder.ToArray());
		Assert.AreEqual(1, view.DetachCount);
		Assert.AreEqual(1, trackedStore.DisposeCount);
	}

	private static DocumentSnapshot GetSnapshot(
		IDocumentStore store,
		DocumentUri documentUri)
	{
		Assert.IsTrue(store.TryGetSnapshot(documentUri, out DocumentSnapshot? snapshot));
		return snapshot!;
	}

	private static Task ImmediateDispatch(Action action)
	{
		action();
		return Task.CompletedTask;
	}

	private sealed class ImmediateUiDispatcher : IUiDispatcherService
	{
		public bool CheckAccess() => true;

		public void Invoke(Action action)
		{
			ArgumentNullException.ThrowIfNull(action);
			action();
		}
	}

	private sealed class TestView : IDocumentDeleteLeaseView, ITextEditTarget
	{
		private readonly List<string>? _actions;
		private DocumentKey? _documentKey;

		public TestView(string projectionId, List<string>? actions = null)
		{
			ViewId = projectionId;
			_actions = actions;
		}

		public event EventHandler<ApplyRequestedEventArgs>? ApplyRequested;

		public string ViewId { get; }

		public DocumentUri? DocumentUri { get; private set; }

		public string Text => string.Empty;

		public void Apply(PreparedTextEdits edits) { }

		public DocumentKey? DocumentKey
		{
			get => _documentKey ?? InitialDocumentKey;
			private set => _documentKey = value;
		}

		public DocumentKey? InitialDocumentKey { get; init; }

		public bool HasPendingEdits { get; set; }

		public bool HasConflict { get; init; }

		public DocumentViewOpenOutcome AttachStatus { get; init; } = DocumentViewOpenOutcome.Opened;

		public bool ThrowOnRefresh { get; set; }

		public bool ThrowOnAcknowledge { get; set; }

		public bool ThrowOnIdentityAcknowledge { get; set; }

		public bool DeleteBarrierActive { get; private set; }

		public bool ThrowOnDeleteBarrier { get; set; }

		public bool WasUnloadedWhenAttached { get; private set; }

		public int OpenCount { get; private set; }

		public int RefreshCount { get; private set; }

		public int DetachCount { get; private set; }

		public int PublishSubscriberCount => ApplyRequested?.GetInvocationList().Length ?? 0;

		public ValueTask<DocumentViewOpenResult> OpenAsync(DocumentSnapshot snapshot, CancellationToken cancellationToken = default)
			=> ValueTask.FromResult(Open(snapshot));

		private DocumentViewOpenResult Open(DocumentSnapshot snapshot)
		{
			WasUnloadedWhenAttached = DocumentKey is null && !HasPendingEdits && !HasConflict;
			OpenCount++;
			if (AttachStatus != DocumentViewOpenOutcome.Opened)
				return new DocumentViewOpenResult(AttachStatus);

			DocumentUri = snapshot.DocumentUri;
			DocumentKey = snapshot.DocumentKey;
			return new DocumentViewOpenResult(DocumentViewOpenOutcome.Opened);
		}

		public ValueTask<DocumentViewRefreshResult> RefreshAsync(DocumentSnapshot snapshot, CancellationToken cancellationToken = default)
			=> ValueTask.FromResult(Refresh(snapshot));

		private DocumentViewRefreshResult Refresh(DocumentSnapshot snapshot)
		{
			RefreshCount++;
			_actions?.Add($"{ViewId}.refresh");
			if (ThrowOnRefresh)
				throw new InvalidOperationException("refresh failed");

			DocumentUri = snapshot.DocumentUri;
			DocumentKey = snapshot.DocumentKey;
			return new DocumentViewRefreshResult(DocumentViewRefreshOutcome.Refreshed);
		}

		public ValueTask<DocumentViewIdentityResult> AcknowledgeIdentityAsync(DocumentViewIdentityChange change, CancellationToken cancellationToken = default)
			=> ValueTask.FromResult(AcknowledgeIdentity(change));

		private DocumentViewIdentityResult AcknowledgeIdentity(DocumentViewIdentityChange change)
		{
			if (ThrowOnIdentityAcknowledge)
				return new DocumentViewIdentityResult(
					DocumentViewIdentityOutcome.Failed,
					new DocumentOperationFailure("IdentityAcknowledgementFailed", "identity acknowledgement failed"));

			DocumentUri = change.Snapshot.DocumentUri;
			DocumentKey = change.Snapshot.DocumentKey;
			return new DocumentViewIdentityResult(DocumentViewIdentityOutcome.Updated);
		}

		public ValueTask<DocumentViewDeleteLeaseResult> EnterDeleteLeaseAsync(CancellationToken cancellationToken = default)
			=> ValueTask.FromResult(EnterDeleteLease());

		private DocumentViewDeleteLeaseResult EnterDeleteLease()
		{
			if (ThrowOnDeleteBarrier)
				return new DocumentViewDeleteLeaseResult(
					DocumentViewDeleteLeaseOutcome.Failed,
					new DocumentOperationFailure("DeleteBarrierFailed", "delete guard failed"));

			DeleteBarrierActive = true;
			return new DocumentViewDeleteLeaseResult(DocumentViewDeleteLeaseOutcome.Entered);
		}

		public ValueTask<DocumentViewDeleteLeaseResult> ReleaseDeleteLeaseAsync(CancellationToken cancellationToken = default)
			=> ValueTask.FromResult(ReleaseDeleteLease());

		private DocumentViewDeleteLeaseResult ReleaseDeleteLease()
		{
			if (ThrowOnDeleteBarrier)
				return new DocumentViewDeleteLeaseResult(
					DocumentViewDeleteLeaseOutcome.Failed,
					new DocumentOperationFailure("DeleteBarrierFailed", "delete guard failed"));

			DeleteBarrierActive = false;
			return new DocumentViewDeleteLeaseResult(DocumentViewDeleteLeaseOutcome.Released);
		}

		public ValueTask<DocumentViewApplyResult> AcknowledgeApplyAsync(DocumentMutationResult result, CancellationToken cancellationToken = default)
			=> ValueTask.FromResult(AcknowledgeApply(result));

		private DocumentViewApplyResult AcknowledgeApply(DocumentMutationResult result)
		{
			_actions?.Add($"{ViewId}.ack");
			if (ThrowOnAcknowledge)
				throw new InvalidOperationException("acknowledgement failed");

			if (result.Snapshot is not null)
				DocumentKey = result.Snapshot.DocumentKey;

			return new DocumentViewApplyResult(DocumentViewApplyOutcome.Applied);
		}

		public ValueTask CloseAsync(CancellationToken cancellationToken = default)
		{
			Close();
			return ValueTask.CompletedTask;
		}

		private void Close()
		{
			DetachCount++;
			if (_actions is not null)
				_actions.Add("view.detach");
		}

		public void RaiseApply(DocumentReplaceRequest request)
			=> ApplyRequested?.Invoke(this, new ApplyRequestedEventArgs(request));
	}

	private sealed class TestFileSystem : IDocumentFileSystem
	{
		private readonly TextFileFormat _fileFormat = DefaultFormat;
		private readonly string _content;

		public TestFileSystem(string content)
		{
			_content = content;
		}

		public int ReadCount { get; private set; }

		public Task<FileReadResult>? PendingRead { get; set; }

		public TaskCompletionSource<object?> ReadStarted { get; private set; } =
			new(TaskCreationOptions.RunContinuationsAsynchronously);

		public void ResetReadStarted()
			=> ReadStarted = new(TaskCreationOptions.RunContinuationsAsynchronously);

		public int CaptureStampCount { get; private set; }

		public Queue<FileStamp> CapturedStamps { get; } = new();

		public async Task<FileReadResult> ReadAsync(string path, CancellationToken cancellationToken)
		{
			ReadCount++;
			ReadStarted.TrySetResult(null);
			if (PendingRead is not null)
				return await PendingRead.WaitAsync(cancellationToken);

			return FileReadResult.FromContent(
				_content,
				_fileFormat,
				new FileStamp(true, _content.Length, DateTime.UnixEpoch, "hash"));
		}

		public Task<FileStamp> CaptureStampAsync(string path, CancellationToken cancellationToken)
		{
			CaptureStampCount++;
			if (CapturedStamps.Count > 0)
				return Task.FromResult(CapturedStamps.Dequeue());

			return Task.FromResult(new FileStamp(true, _content.Length, DateTime.UnixEpoch, "hash"));
		}

		public async Task<FileReplacementResult> WriteFileAsync(
			string destinationPath,
			ReadOnlyMemory<byte> content,
			FileStamp expectedStamp,
			CancellationToken cancellationToken)
		{
			ReplacementStarted.TrySetResult(null);
			if (PendingReplacement is not null)
				return await PendingReplacement.WaitAsync(cancellationToken);

			return new FileReplacementResult(
				FileReplacementOutcome.Replaced,
				new FileStamp(true, content.Length, DateTime.UnixEpoch, "written"));
		}

		public Task<FileMoveResult> MoveAsync(
			string sourcePath,
			string destinationPath,
			FileStamp expectedSourceStamp,
			DocumentIdentityPolicy identity,
			CancellationToken cancellationToken)
			=> Task.FromResult(new FileMoveResult(
				FileMoveOutcome.Moved,
				expectedSourceStamp));

		public Task<FileMoveResult> MoveDirectoryAsync(
			string sourcePath,
			string destinationPath,
			DocumentIdentityPolicy identity,
			CancellationToken cancellationToken)
			=> Task.FromResult(new FileMoveResult(FileMoveOutcome.Moved));

		public Task<FileDeleteResult>? PendingDelete { get; set; }

		public Task<FileReplacementResult>? PendingReplacement { get; set; }

		public TaskCompletionSource<object?> ReplacementStarted { get; } =
			new(TaskCreationOptions.RunContinuationsAsynchronously);

		public TaskCompletionSource<object?> DeleteStarted { get; } =
			new(TaskCreationOptions.RunContinuationsAsynchronously);

		public Task<FileDeleteResult> DeleteAsync(
			string path,
			FileStamp expectedStamp,
			CancellationToken cancellationToken)
		{
			DeleteStarted.TrySetResult(null);
			return PendingDelete?.WaitAsync(cancellationToken)
				?? Task.FromResult(new FileDeleteResult(FileDeleteOutcome.Deleted));
		}

		public Task<FileDeleteResult> DeleteDirectoryAsync(
			string path,
			CancellationToken cancellationToken)
			=> Task.FromResult(new FileDeleteResult(FileDeleteOutcome.Deleted));

		public Task<FileDirectoryCreationResult> CreateDirectoryAsync(string path, CancellationToken cancellationToken)
			=> Task.FromResult(new FileDirectoryCreationResult(FileDirectoryCreationOutcome.Created));
	}

	private sealed class TrackingStore : IDocumentStore
	{
		private readonly List<string> _disposalOrder;
		private readonly DocumentSnapshot _snapshot;

		public TrackingStore(List<string> disposalOrder)
		{
			_disposalOrder = disposalOrder;
			_snapshot = new DocumentSnapshot(
				new DocumentKey(Guid.NewGuid()),
				DocumentUri.FromLocalPath(TestPath("composition.lua")),
				"composition.lua",
				0,
				0,
				false,
				new StringTextSnapshot("initial"),
				DefaultFormat,
				new FileStamp(true, 7, DateTime.UnixEpoch, "hash"));
		}

		public int DisposeCount { get; private set; }

		public Task<DocumentOpenResult> OpenAsync(
			string? filePath,
			DocumentOpenOptions? options,
			CancellationToken cancellationToken = default)
			=> Task.FromResult(new DocumentOpenResult(DocumentOpenOutcome.Opened, _snapshot));

		public DocumentOpenResult CreateUntitled(string initialText = "", DocumentOpenOptions? options = null)
			=> throw new NotSupportedException();

		public bool TryGetSnapshot(DocumentUri? documentUri, [NotNullWhen(true)] out DocumentSnapshot? snapshot)
		{
			snapshot = _snapshot;
			return true;
		}

		public IReadOnlyList<DocumentSnapshot> GetSnapshots()
			=> [_snapshot];

		public IReadOnlyList<DocumentSnapshot> GetSnapshotsUnderFolder(string? directoryPath)
			=> [_snapshot];

		public DocumentStoreOptions Options => DocumentStoreOptions.Default;

		public DocumentMutationResult Replace(DocumentReplaceRequest request)
			=> new(DocumentMutationOutcome.NoChange, request.Identity, _snapshot);

		public Task<DocumentCommitResult> CommitAsync(
			DocumentCommitRequest request,
			CancellationToken cancellationToken = default)
			=> Task.FromResult(new DocumentCommitResult(
				DocumentCommitOutcome.Committed,
				request.Identity,
				_snapshot));

		public Task<DocumentReloadResult> ReloadAsync(
			DocumentReloadRequest request,
			CancellationToken cancellationToken = default)
			=> Task.FromResult(new DocumentReloadResult(
				DocumentReloadOutcome.Unchanged,
				request.Identity,
				_snapshot));

		public Task<DocumentConflictResolutionResult> ResolveExternalConflictAsync(
			DocumentConflictResolutionRequest request,
			CancellationToken cancellationToken = default)
			=> throw new NotSupportedException();

		public DocumentReleaseResult Release(DocumentReleaseRequest request)
			=> throw new NotSupportedException();

		public DocumentMutationResult Discard(DocumentDiscardRequest request)
			=> new(DocumentMutationOutcome.NoChange, request.Identity, _snapshot);

		public Task<DocumentRenameResult> RenameAsync(
			DocumentRenameRequest request,
			CancellationToken cancellationToken = default)
			=> throw new NotSupportedException();

		public Task<DocumentSaveAsResult> SaveAsAsync(
			DocumentSaveAsRequest request,
			CancellationToken cancellationToken = default)
			=> throw new NotSupportedException();

		public Task<DocumentDeleteResult> DeleteAsync(
			DocumentDeleteRequest request,
			CancellationToken cancellationToken = default)
			=> throw new NotSupportedException();

		public Task<DocumentFolderRenameResult> RenameFolderAsync(
			DocumentFolderRenameRequest request,
			CancellationToken cancellationToken = default)
			=> throw new NotSupportedException();

		public Task<DocumentFolderDeleteResult> DeleteFolderAsync(
			DocumentFolderDeleteRequest request,
			CancellationToken cancellationToken = default)
			=> throw new NotSupportedException();

		public ValueTask DisposeAsync()
		{
			DisposeCount++;
			_disposalOrder.Add("store.dispose");
			return ValueTask.CompletedTask;
		}
	}
}