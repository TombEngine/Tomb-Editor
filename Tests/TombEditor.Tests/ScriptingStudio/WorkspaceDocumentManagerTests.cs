#nullable enable

using Microsoft.Extensions.DependencyInjection;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.ScriptingStudio.Composition;
using TombIDE.ScriptingStudio.Workspace;
using Nickelony.IDEKit.Core.Editing;
using Nickelony.IDEKit.Core.Paths;
using Nickelony.IDEKit.Core.Text;
using Nickelony.IDEKit.Workspace;
using Nickelony.IDEKit.Workspace.Documents;
using Nickelony.IDEKit.Workspace.FileSystem;
using Nickelony.IDEKit.Workspace.Views;
using Nickelony.IDEKit.Workspace.Views.Coordination;
using TombIDE.Shared.Messaging;

namespace TombEditor.Tests.ScriptingStudio;

[TestClass]
[TestCategory("TextEditorBaseModernization")]
public sealed class WorkspaceDocumentManagerTests
{
	private static readonly TextFileFormat DefaultFormat = new(
		TextEncodingKind.Utf8,
		false,
		LineTerminatorStyle.Lf);

	private static readonly WorkspaceDocumentOpenOptions OpenOptions = new(
		TextEncodingKind.Utf8,
		DefaultFormat);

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
		await using var store = new WorkspaceDocumentStore(fileSystem);
		await using var manager = new WorkspaceViewCoordinator(store, InlineUiDispatcher.Instance);
		var view = new TestView("text");

		WorkspaceViewCoordinatorOpenResult result = await manager.OpenWithViewAsync(
			TestPath("script.lua"),
			OpenOptions,
			view);

		Assert.AreEqual(WorkspaceViewCoordinatorOpenOutcome.Opened, result.Outcome);
		Assert.IsTrue(view.WasUnloadedWhenAttached);
		Assert.AreEqual(1, view.OpenCount);
		Assert.AreEqual(1, view.PublishSubscriberCount);
		Assert.AreEqual(1, fileSystem.ReadCount);
	}

	[TestMethod]
	public async Task OpenWithView_RejectsLoadedPendingAndAlreadyRegisteredViews()
	{
		var fileSystem = new TestFileSystem("initial");
		await using var store = new WorkspaceDocumentStore(fileSystem);
		await using var manager = new WorkspaceViewCoordinator(store, InlineUiDispatcher.Instance);

		var pendingView = new TestView("pending") { HasPendingEdits = true };
		WorkspaceViewCoordinatorOpenResult pending = await manager.OpenWithViewAsync(
			TestPath("pending.lua"),
			OpenOptions,
			pendingView);

		var loadedView = new TestView("loaded")
		{
			InitialDocumentKey = new WorkspaceDocumentKey(Guid.NewGuid())
		};
		WorkspaceViewCoordinatorOpenResult loaded = await manager.OpenWithViewAsync(
			TestPath("loaded.lua"),
			OpenOptions,
			loadedView);

		var attachedView = new TestView("attached");
		WorkspaceViewCoordinatorOpenResult attached = await manager.OpenWithViewAsync(
			TestPath("attached.lua"),
			OpenOptions,
			attachedView);
		WorkspaceViewCoordinatorOpenResult duplicate = await manager.OpenWithViewAsync(
			TestPath("attached.lua"),
			OpenOptions,
			attachedView);

		Assert.AreEqual(WorkspaceViewCoordinatorOpenOutcome.ViewUnavailable, pending.Outcome);
		Assert.AreEqual(WorkspaceViewCoordinatorOpenOutcome.ViewUnavailable, loaded.Outcome);
		Assert.AreEqual(WorkspaceViewCoordinatorOpenOutcome.Opened, attached.Outcome);
		Assert.AreEqual(WorkspaceViewCoordinatorOpenOutcome.AlreadyOpen, duplicate.Outcome);
		Assert.AreEqual(1, fileSystem.ReadCount);
		Assert.AreEqual(0, pendingView.OpenCount);
		Assert.AreEqual(0, loadedView.OpenCount);
		Assert.AreEqual(1, attachedView.OpenCount);
	}

	[TestMethod]
	public async Task FailedOpen_ClosesPartialViewAndDoesNotRegisterIt()
	{
		var fileSystem = new TestFileSystem("initial");
		await using var store = new WorkspaceDocumentStore(fileSystem);
		await using var manager = new WorkspaceViewCoordinator(store, InlineUiDispatcher.Instance);
		var view = new TestView("failed")
		{
			AttachStatus = WorkspaceDocumentViewOpenOutcome.Unavailable
		};

		WorkspaceViewCoordinatorOpenResult result = await manager.OpenWithViewAsync(
			TestPath("failed.lua"),
			OpenOptions,
			view);

		Assert.AreEqual(WorkspaceViewCoordinatorOpenOutcome.ViewRejected, result.Outcome);
		Assert.AreEqual(1, view.DetachCount);
		Assert.AreEqual(0, view.PublishSubscriberCount);
	}

	[TestMethod]
	public async Task Replace_AcknowledgesSourceBeforePeerAndRecoversFailedPeer()
	{
		var fileSystem = new TestFileSystem("initial");
		await using var store = new WorkspaceDocumentStore(fileSystem);
		var actions = new List<string>();
		await using var manager = new WorkspaceViewCoordinator(store, InlineUiDispatcher.Instance);
		var source = new TestView("source", actions);
		var peer = new TestView("peer", actions) { ThrowOnRefresh = true };

		WorkspaceDocumentSnapshot initial = (await manager.OpenWithViewAsync(
			TestPath("script.lua"),
			OpenOptions,
			source)).Snapshot!;
		await manager.OpenWithViewAsync(TestPath("script.lua"), OpenOptions, peer);

		source.RaiseApply(new WorkspaceDocumentReplaceRequest(
			new(initial.DocumentKey, initial.DocumentId, initial.Version),
			"changed",
			initial.FileFormat));

		Assert.AreEqual("source.ack", actions[0]);
		Assert.AreEqual("peer.refresh", actions[1]);

		WorkspaceDocumentSnapshot changed = GetSnapshot(store, initial.DocumentId);
		WorkspaceViewCoordinatorDocumentResult<WorkspaceDocumentCommitResult> retried = await manager.CommitAsync(new WorkspaceDocumentCommitRequest(
			new(changed.DocumentKey, changed.DocumentId, changed.Version),
			changed.OnDiskStamp));

		// A commit is not blocked by a peer whose only outstanding state is a prior synchronization
		// failure: the write proceeds and the post-commit refresh retries the failed peer.
		Assert.IsNotNull(retried.StoreResult);
		Assert.AreEqual(WorkspaceDocumentCommitOutcome.Committed, retried.StoreResult?.Outcome);
		Assert.AreEqual(WorkspaceDocumentViewSynchronizationOutcome.Unsynchronized, retried.ViewSynchronization.Outcome);
		CollectionAssert.AreEqual(new[] { "peer" }, retried.ViewSynchronization.Issues.Select(issue => issue.ViewId).ToArray());
		Assert.IsTrue(fileSystem.ReplacementStarted.Task.IsCompleted, "The retried commit did not write to disk.");

		peer.ThrowOnRefresh = false;
		WorkspaceDocumentSnapshot afterCommit = retried.StoreResult?.Snapshot!;
		WorkspaceViewCoordinatorUnblockedResult<WorkspaceDocumentMutationResult> refreshed = await manager.ReplaceAsync(new WorkspaceDocumentReplaceRequest(
			new(afterCommit.DocumentKey, afterCommit.DocumentId, afterCommit.Version),
			"changed again",
			afterCommit.FileFormat));

		Assert.AreEqual(WorkspaceDocumentMutationOutcome.Changed, refreshed.StoreResult.Outcome);
		WorkspaceDocumentSnapshot current = refreshed.StoreResult.Snapshot!;
		WorkspaceViewCoordinatorDocumentResult<WorkspaceDocumentCommitResult> committed = await manager.CommitAsync(new WorkspaceDocumentCommitRequest(
			new(current.DocumentKey, current.DocumentId, current.Version),
			current.OnDiskStamp));

		Assert.AreEqual(WorkspaceDocumentCommitOutcome.Committed, committed.StoreResult?.Outcome);
		Assert.AreEqual(WorkspaceDocumentViewSynchronizationOutcome.Synchronized, committed.ViewSynchronization.Outcome);

		// The peer failed once on apply and once on the commit retry; the second replace's refresh
		// recovered it (commits keep the document version, so the final commit refreshes nothing).
		Assert.AreEqual(3, peer.RefreshCount);
	}

	[TestMethod]
	public async Task ThrowingAcknowledgement_IsRecoveredByCommitRefresh()
	{
		var fileSystem = new TestFileSystem("initial");
		await using var store = new WorkspaceDocumentStore(fileSystem);
		await using var manager = new WorkspaceViewCoordinator(store, InlineUiDispatcher.Instance);
		var source = new TestView("source") { ThrowOnAcknowledge = true };
		var peer = new TestView("peer");

		WorkspaceDocumentSnapshot initial = (await manager.OpenWithViewAsync(
			TestPath("script.lua"),
			OpenOptions,
			source)).Snapshot!;
		await manager.OpenWithViewAsync(TestPath("script.lua"), OpenOptions, peer);

		source.RaiseApply(new WorkspaceDocumentReplaceRequest(
			new(initial.DocumentKey, initial.DocumentId, initial.Version),
			"changed",
			initial.FileFormat));

		WorkspaceDocumentSnapshot changed = GetSnapshot(store, initial.DocumentId);
		WorkspaceViewCoordinatorDocumentResult<WorkspaceDocumentCommitResult> commit = await manager.CommitAsync(new WorkspaceDocumentCommitRequest(
			new(changed.DocumentKey, changed.DocumentId, changed.Version),
			changed.OnDiskStamp));

		// A throwing acknowledgement marks the source view as unsynchronized instead of blocking the
		// commit; the post-commit refresh retries the view and clears the state.
		Assert.IsNotNull(commit.StoreResult);
		Assert.AreEqual(WorkspaceDocumentCommitOutcome.Committed, commit.StoreResult?.Outcome);
		Assert.AreEqual(WorkspaceDocumentViewSynchronizationOutcome.Synchronized, commit.ViewSynchronization.Outcome);
		Assert.IsTrue(fileSystem.ReplacementStarted.Task.IsCompleted, "The commit did not write to disk.");
		source.ThrowOnAcknowledge = false;
		WorkspaceDocumentSnapshot afterCommit = commit.StoreResult?.Snapshot!;
		WorkspaceViewCoordinatorUnblockedResult<WorkspaceDocumentMutationResult> refreshed = await manager.ReplaceAsync(new WorkspaceDocumentReplaceRequest(
			new(afterCommit.DocumentKey, afterCommit.DocumentId, afterCommit.Version),
			"changed again",
			afterCommit.FileFormat));
		WorkspaceDocumentSnapshot current = refreshed.StoreResult.Snapshot!;
		WorkspaceViewCoordinatorDocumentResult<WorkspaceDocumentCommitResult> committed = await manager.CommitAsync(new WorkspaceDocumentCommitRequest(
			new(current.DocumentKey, current.DocumentId, current.Version),
			current.OnDiskStamp));

		Assert.AreEqual(WorkspaceDocumentCommitOutcome.Committed, committed.StoreResult?.Outcome);
	}

	[TestMethod]
	public async Task Commit_PostflightReportsViewThatBecomesPendingDuringWrite()
	{
		var fileSystem = new TestFileSystem("initial");
		var pendingReplacement = new TaskCompletionSource<WorkspaceFileReplacementResult>(TaskCreationOptions.RunContinuationsAsynchronously);
		fileSystem.PendingReplacement = pendingReplacement.Task;
		await using var store = new WorkspaceDocumentStore(fileSystem);
		await using var manager = new WorkspaceViewCoordinator(store, InlineUiDispatcher.Instance);
		var source = new TestView("source");
		var peer = new TestView("peer");

		WorkspaceDocumentSnapshot initial = (await manager.OpenWithViewAsync(
			TestPath("script.lua"),
			OpenOptions,
			source)).Snapshot!;
		await manager.OpenWithViewAsync(TestPath("script.lua"), OpenOptions, peer);
		source.RaiseApply(new WorkspaceDocumentReplaceRequest(
			new(initial.DocumentKey, initial.DocumentId, initial.Version),
			"changed",
			initial.FileFormat));

		WorkspaceDocumentSnapshot changed = GetSnapshot(store, initial.DocumentId);
		Task<WorkspaceViewCoordinatorDocumentResult<WorkspaceDocumentCommitResult>> commit = manager.CommitAsync(new WorkspaceDocumentCommitRequest(
			new(changed.DocumentKey, changed.DocumentId, changed.Version),
			changed.OnDiskStamp));
		await fileSystem.ReplacementStarted.Task;
		peer.HasPendingEdits = true;
		pendingReplacement.SetResult(new WorkspaceFileReplacementResult(
			WorkspaceFileReplacementOutcome.Replaced,
			new FileStamp(true, 7, DateTime.UnixEpoch.AddMinutes(1), "committed")));

		WorkspaceViewCoordinatorDocumentResult<WorkspaceDocumentCommitResult> result = await commit;

		Assert.AreEqual(WorkspaceDocumentCommitOutcome.Committed, result.StoreResult?.Outcome);
		Assert.AreEqual(WorkspaceDocumentViewSynchronizationOutcome.Unsynchronized, result.ViewSynchronization.Outcome);
		CollectionAssert.AreEqual(new[] { "peer" }, result.ViewSynchronization.Issues.Select(issue => issue.ViewId).ToArray());
	}

	[TestMethod]
	public async Task ResolveConflict_UseDiskReportsViewThatBecomesPendingDuringRead()
	{
		var fileSystem = new TestFileSystem("initial");
		var pendingRead = new TaskCompletionSource<WorkspaceFileReadResult>(TaskCreationOptions.RunContinuationsAsynchronously);
		await using var store = new WorkspaceDocumentStore(fileSystem);
		await using var manager = new WorkspaceViewCoordinator(store, InlineUiDispatcher.Instance);
		var source = new TestView("source");
		var peer = new TestView("peer");

		WorkspaceDocumentSnapshot initial = (await manager.OpenWithViewAsync(TestPath("script.lua"), OpenOptions, source)).Snapshot!;
		await manager.OpenWithViewAsync(TestPath("script.lua"), OpenOptions, peer);
		fileSystem.ResetReadStarted();
		fileSystem.PendingRead = pendingRead.Task;
		source.RaiseApply(new WorkspaceDocumentReplaceRequest(
			new(initial.DocumentKey, initial.DocumentId, initial.Version),
			"changed",
			initial.FileFormat));
		WorkspaceDocumentSnapshot changed = GetSnapshot(store, initial.DocumentId);
		Task<WorkspaceViewCoordinatorDocumentResult<WorkspaceDocumentConflictResolutionResult>> resolution = manager.ResolveExternalConflictAsync(
			new WorkspaceDocumentConflictResolutionRequest(
				new(changed.DocumentKey, changed.DocumentId, changed.Version),
				initial.OnDiskStamp,
				WorkspaceDocumentConflictResolutionMode.ResolveWithDisk));
		await fileSystem.ReadStarted.Task;
		peer.HasPendingEdits = true;
		pendingRead.SetResult(WorkspaceFileReadResult.FromContent("disk", DefaultFormat, initial.OnDiskStamp));

		WorkspaceViewCoordinatorDocumentResult<WorkspaceDocumentConflictResolutionResult> result = await resolution;

		Assert.AreEqual(WorkspaceDocumentConflictResolutionOutcome.ResolvedWithDisk, result.StoreResult?.Outcome);
		Assert.AreEqual(WorkspaceDocumentViewSynchronizationOutcome.Unsynchronized, result.ViewSynchronization.Outcome);
		CollectionAssert.AreEqual(new[] { "peer" }, result.ViewSynchronization.Issues.Select(issue => issue.ViewId).ToArray());
	}

	[TestMethod]
	public async Task ResolveConflict_UseLogicalReportsViewThatBecomesPendingDuringWrite()
	{
		var fileSystem = new TestFileSystem("initial");
		var pendingReplacement = new TaskCompletionSource<WorkspaceFileReplacementResult>(TaskCreationOptions.RunContinuationsAsynchronously);
		fileSystem.PendingReplacement = pendingReplacement.Task;
		await using var store = new WorkspaceDocumentStore(fileSystem);
		await using var manager = new WorkspaceViewCoordinator(store, InlineUiDispatcher.Instance);
		var source = new TestView("source");
		var peer = new TestView("peer");

		WorkspaceDocumentSnapshot initial = (await manager.OpenWithViewAsync(TestPath("script.lua"), OpenOptions, source)).Snapshot!;
		await manager.OpenWithViewAsync(TestPath("script.lua"), OpenOptions, peer);
		source.RaiseApply(new WorkspaceDocumentReplaceRequest(
			new(initial.DocumentKey, initial.DocumentId, initial.Version),
			"changed",
			initial.FileFormat));
		WorkspaceDocumentSnapshot changed = GetSnapshot(store, initial.DocumentId);
		Task<WorkspaceViewCoordinatorDocumentResult<WorkspaceDocumentConflictResolutionResult>> resolution = manager.ResolveExternalConflictAsync(
			new WorkspaceDocumentConflictResolutionRequest(
				new(changed.DocumentKey, changed.DocumentId, changed.Version),
				new FileStamp(true, 8, DateTime.UnixEpoch.AddMinutes(1), "external"),
				WorkspaceDocumentConflictResolutionMode.ResolveWithLogical));
		await fileSystem.ReplacementStarted.Task;
		peer.HasPendingEdits = true;
		pendingReplacement.SetResult(new WorkspaceFileReplacementResult(
			WorkspaceFileReplacementOutcome.Replaced,
			new FileStamp(true, 7, DateTime.UnixEpoch.AddMinutes(1), "committed")));

		WorkspaceViewCoordinatorDocumentResult<WorkspaceDocumentConflictResolutionResult> result = await resolution;

		Assert.AreEqual(WorkspaceDocumentConflictResolutionOutcome.ResolvedWithLogical, result.StoreResult?.Outcome);
		Assert.AreEqual(WorkspaceDocumentViewSynchronizationOutcome.Unsynchronized, result.ViewSynchronization.Outcome);
		CollectionAssert.AreEqual(new[] { "peer" }, result.ViewSynchronization.Issues.Select(issue => issue.ViewId).ToArray());
	}

	[TestMethod]
	public async Task Delete_BlocksViewsUntilStoreDeletionThenClosesThem()
	{
		var fileSystem = new TestFileSystem("initial");
		var pendingDelete = new TaskCompletionSource<WorkspaceFileDeleteResult>(TaskCreationOptions.RunContinuationsAsynchronously);
		fileSystem.PendingDelete = pendingDelete.Task;
		await using var store = new WorkspaceDocumentStore(fileSystem);
		await using var manager = new WorkspaceViewCoordinator(store, InlineUiDispatcher.Instance);
		var first = new TestView("first");
		var second = new TestView("second");

		WorkspaceDocumentSnapshot initial = (await manager.OpenWithViewAsync(TestPath("script.lua"), OpenOptions, first)).Snapshot!;
		await manager.OpenWithViewAsync(TestPath("script.lua"), OpenOptions, second);
		Task<WorkspaceViewCoordinatorDocumentResult<WorkspaceDocumentDeleteResult>> delete = manager.DeleteAsync(new WorkspaceDocumentDeleteRequest(
			new(initial.DocumentKey, initial.DocumentId, initial.Version),
			initial.OnDiskStamp));
		await fileSystem.DeleteStarted.Task;

		Assert.IsTrue(first.DeleteBarrierActive);
		Assert.IsTrue(second.DeleteBarrierActive);
		pendingDelete.SetResult(new WorkspaceFileDeleteResult(WorkspaceFileDeleteOutcome.Deleted));

		WorkspaceViewCoordinatorDocumentResult<WorkspaceDocumentDeleteResult> result = await delete;

		Assert.AreEqual(WorkspaceDocumentDeleteOutcome.Deleted, result.StoreResult?.Outcome);
		Assert.AreEqual(1, first.DetachCount);
		Assert.AreEqual(1, second.DetachCount);
		Assert.IsFalse(first.DeleteBarrierActive);
		Assert.IsFalse(second.DeleteBarrierActive);
	}

	[TestMethod]
	public async Task RenameDirectory_RekeysRetainedDescendantAndAcknowledgesView()
	{
		var fileSystem = new TestFileSystem("initial");
		await using var store = new WorkspaceDocumentStore(fileSystem);
		await using var manager = new WorkspaceViewCoordinator(store, InlineUiDispatcher.Instance);
		var view = new TestView("text");
		WorkspaceDocumentSnapshot initial = (await manager.OpenWithViewAsync(
			TestPath("folder", "one.lua"),
			OpenOptions,
			view)).Snapshot!;

		WorkspaceViewCoordinatorDirectoryResult<WorkspaceDocumentDirectoryRenameResult> result = await manager.RenameDirectoryAsync(
			new WorkspaceDocumentDirectoryRenameRequest(
				TestPath("folder"),
				TestPath("moved")));

		Assert.AreEqual(WorkspaceDocumentDirectoryRenameOutcome.Renamed, result.StoreResult?.Outcome);
		WorkspaceDocumentSnapshot renamed = result.StoreResult!.Snapshots[0];
		Assert.AreEqual(TestPath("moved", "one.lua"), renamed.DocumentId);
		Assert.AreEqual(renamed.DocumentId, view.DocumentId);
		Assert.AreEqual(renamed.DocumentKey, view.DocumentKey);
		Assert.IsFalse(store.TryGetSnapshot(initial.DocumentId, out _));
		Assert.IsTrue(store.TryGetSnapshot(renamed.DocumentId, out _));
	}

	[TestMethod]
	public async Task RenameDirectory_AcknowledgementFailureKeepsStoreIdentityAndReportsView()
	{
		var fileSystem = new TestFileSystem("initial");
		await using var store = new WorkspaceDocumentStore(fileSystem);
		await using var manager = new WorkspaceViewCoordinator(store, InlineUiDispatcher.Instance);
		var view = new TestView("text") { ThrowOnIdentityAcknowledge = true };
		WorkspaceDocumentSnapshot initial = (await manager.OpenWithViewAsync(
			TestPath("folder", "one.lua"),
			OpenOptions,
			view)).Snapshot!;

		WorkspaceViewCoordinatorDirectoryResult<WorkspaceDocumentDirectoryRenameResult> result = await manager.RenameDirectoryAsync(
			new WorkspaceDocumentDirectoryRenameRequest(
				TestPath("folder"),
				TestPath("moved")));

		Assert.AreEqual(WorkspaceDocumentDirectoryRenameOutcome.Renamed, result.StoreResult?.Outcome);
		Assert.AreEqual(WorkspaceDocumentViewSynchronizationOutcome.Unsynchronized, result.ViewSynchronization.Outcome);
		CollectionAssert.AreEqual(new[] { "text" }, result.ViewSynchronization.Issues.Select(issue => issue.ViewId).ToArray());
		WorkspaceDocumentSnapshot renamed = result.StoreResult!.Snapshots[0];
		Assert.IsFalse(store.TryGetSnapshot(initial.DocumentId, out _));
		Assert.IsTrue(store.TryGetSnapshot(renamed.DocumentId, out _));
	}

	[TestMethod]
	public async Task Rename_AcknowledgesOpenedViewAndPreservesKey()
	{
		var fileSystem = new TestFileSystem("initial");
		await using var store = new WorkspaceDocumentStore(fileSystem);
		await using var manager = new WorkspaceViewCoordinator(store, InlineUiDispatcher.Instance);
		var view = new TestView("text");
		WorkspaceDocumentSnapshot initial = (await manager.OpenWithViewAsync(TestPath("script.lua"), OpenOptions, view)).Snapshot!;

		WorkspaceViewCoordinatorUnblockedResult<WorkspaceDocumentRenameResult> result = await manager.RenameAsync(new WorkspaceDocumentRenameRequest(
			new(initial.DocumentKey, initial.DocumentId, initial.Version),
			initial.OnDiskStamp,
			TestPath("renamed.lua")));

		Assert.AreEqual(WorkspaceDocumentRenameOutcome.Renamed, result.StoreResult?.Outcome);
		Assert.AreEqual(initial.DocumentKey, result.StoreResult?.Snapshot!.DocumentKey);
		Assert.AreEqual(result.StoreResult?.Snapshot.DocumentId, view.DocumentId);
		Assert.AreEqual(result.StoreResult?.Snapshot.DocumentKey, view.DocumentKey);
	}

	[TestMethod]
	public async Task SaveAs_AcknowledgesOpenedViewAndPreservesKey()
	{
		var fileSystem = new TestFileSystem("initial");
		await using var store = new WorkspaceDocumentStore(fileSystem);
		await using var manager = new WorkspaceViewCoordinator(store, InlineUiDispatcher.Instance);
		var view = new TestView("text");
		WorkspaceDocumentSnapshot initial = (await manager.OpenWithViewAsync(TestPath("script.lua"), OpenOptions, view)).Snapshot!;
		fileSystem.CapturedStamps.Enqueue(initial.OnDiskStamp);
		fileSystem.CapturedStamps.Enqueue(FileStamp.Missing);

		WorkspaceViewCoordinatorUnblockedResult<WorkspaceDocumentSaveAsResult> result = await manager.SaveAsAsync(new WorkspaceDocumentSaveAsRequest(
			new(initial.DocumentKey, initial.DocumentId, initial.Version),
			initial.OnDiskStamp,
			TestPath("saved-as.lua")));

		Assert.AreEqual(WorkspaceDocumentSaveAsOutcome.SavedAs, result.StoreResult?.Outcome);
		Assert.AreEqual(initial.DocumentKey, result.StoreResult?.Snapshot!.DocumentKey);
		Assert.AreEqual(result.StoreResult?.Snapshot.DocumentId, view.DocumentId);
		Assert.AreEqual(result.StoreResult?.Snapshot.DocumentKey, view.DocumentKey);
	}

	[TestMethod]
	public async Task StopAsync_DetachesOnceRejectsNewWorkAndPreventsLatePublication()
	{
		var fileSystem = new TestFileSystem("initial");
		await using var store = new WorkspaceDocumentStore(fileSystem);
		var view = new TestView("text");
		var manager = new WorkspaceViewCoordinator(store, InlineUiDispatcher.Instance);
		WorkspaceDocumentSnapshot snapshot = (await manager.OpenWithViewAsync(
			TestPath("script.lua"),
			OpenOptions,
			view)).Snapshot!;

		Task firstStop = manager.StopAsync();
		Task secondStop = manager.StopAsync();
		await firstStop;
		await secondStop;
		view.RaiseApply(new WorkspaceDocumentReplaceRequest(
			new(snapshot.DocumentKey, snapshot.DocumentId, snapshot.Version),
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
		services.AddScoped<IWorkspaceDocumentStore>(_ => trackedStore);

		using ServiceProvider serviceProvider = services.BuildServiceProvider();
		AsyncServiceScope scope = serviceProvider.CreateAsyncScope();
		IWorkspaceViewCoordinator firstBridge = scope.ServiceProvider.GetRequiredService<IWorkspaceViewCoordinator>();
		IWorkspaceViewCoordinator secondBridge = scope.ServiceProvider.GetRequiredService<IWorkspaceViewCoordinator>();
		IWorkspaceDocumentStore firstStore = scope.ServiceProvider.GetRequiredService<IWorkspaceDocumentStore>();
		IWorkspaceDocumentStore secondStore = scope.ServiceProvider.GetRequiredService<IWorkspaceDocumentStore>();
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

	private static WorkspaceDocumentSnapshot GetSnapshot(
		IWorkspaceDocumentStore store,
		string documentId)
	{
		Assert.IsTrue(store.TryGetSnapshot(documentId, out WorkspaceDocumentSnapshot? snapshot));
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

	private sealed class TestView : IWorkspaceDocumentDeleteLeaseView, ITextEditTarget
	{
		private readonly List<string>? _actions;
		private WorkspaceDocumentKey? _documentKey;

		public TestView(string projectionId, List<string>? actions = null)
		{
			ViewId = projectionId;
			_actions = actions;
		}

		public event EventHandler<ApplyRequestedEventArgs>? ApplyRequested;

		public string ViewId { get; }

		public string DocumentId { get; private set; } = string.Empty;

		public string Text => string.Empty;

		public void Apply(PreparedTextEdits edits) { }

		public WorkspaceDocumentKey? DocumentKey
		{
			get => _documentKey ?? InitialDocumentKey;
			private set => _documentKey = value;
		}

		public WorkspaceDocumentKey? InitialDocumentKey { get; init; }

		public bool HasPendingEdits { get; set; }

		public bool HasConflict { get; init; }

		public WorkspaceDocumentViewOpenOutcome AttachStatus { get; init; } = WorkspaceDocumentViewOpenOutcome.Opened;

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

		public WorkspaceDocumentViewOpenResult Open(WorkspaceDocumentSnapshot snapshot)
		{
			WasUnloadedWhenAttached = DocumentKey is null && !HasPendingEdits && !HasConflict;
			OpenCount++;
			if (AttachStatus != WorkspaceDocumentViewOpenOutcome.Opened)
				return new WorkspaceDocumentViewOpenResult(AttachStatus);

			DocumentId = snapshot.DocumentId;
			DocumentKey = snapshot.DocumentKey;
			return new WorkspaceDocumentViewOpenResult(WorkspaceDocumentViewOpenOutcome.Opened);
		}

		public WorkspaceDocumentViewRefreshResult Refresh(WorkspaceDocumentSnapshot snapshot)
		{
			RefreshCount++;
			_actions?.Add($"{ViewId}.refresh");
			if (ThrowOnRefresh)
				throw new InvalidOperationException("refresh failed");

			DocumentId = snapshot.DocumentId;
			DocumentKey = snapshot.DocumentKey;
			return new WorkspaceDocumentViewRefreshResult(WorkspaceDocumentViewRefreshOutcome.Refreshed);
		}

		public WorkspaceDocumentViewIdentityResult AcknowledgeIdentity(WorkspaceDocumentViewIdentityChange change)
		{
			if (ThrowOnIdentityAcknowledge)
				return new WorkspaceDocumentViewIdentityResult(
					WorkspaceDocumentViewIdentityOutcome.Failed,
					new WorkspaceOperationFailure("IdentityAcknowledgementFailed", "identity acknowledgement failed"));

			DocumentId = change.Snapshot.DocumentId;
			DocumentKey = change.Snapshot.DocumentKey;
			return new WorkspaceDocumentViewIdentityResult(WorkspaceDocumentViewIdentityOutcome.Updated);
		}

		public WorkspaceDocumentViewDeleteLeaseResult ApplyDeleteLease()
		{
			if (ThrowOnDeleteBarrier)
				return new WorkspaceDocumentViewDeleteLeaseResult(
					WorkspaceDocumentViewDeleteLeaseOutcome.Failed,
					new WorkspaceOperationFailure("DeleteBarrierFailed", "delete guard failed"));

			DeleteBarrierActive = true;
			return new WorkspaceDocumentViewDeleteLeaseResult(WorkspaceDocumentViewDeleteLeaseOutcome.Succeeded);
		}

		public WorkspaceDocumentViewDeleteLeaseResult ReleaseDeleteLease()
		{
			if (ThrowOnDeleteBarrier)
				return new WorkspaceDocumentViewDeleteLeaseResult(
					WorkspaceDocumentViewDeleteLeaseOutcome.Failed,
					new WorkspaceOperationFailure("DeleteBarrierFailed", "delete guard failed"));

			DeleteBarrierActive = false;
			return new WorkspaceDocumentViewDeleteLeaseResult(WorkspaceDocumentViewDeleteLeaseOutcome.Succeeded);
		}

		public WorkspaceDocumentViewApplyResult AcknowledgeApply(WorkspaceDocumentMutationResult result)
		{
			_actions?.Add($"{ViewId}.ack");
			if (ThrowOnAcknowledge)
				throw new InvalidOperationException("acknowledgement failed");

			if (result.Snapshot is not null)
				DocumentKey = result.Snapshot.DocumentKey;

			return new WorkspaceDocumentViewApplyResult(WorkspaceDocumentViewApplyOutcome.Applied);
		}

		public void Close()
		{
			DetachCount++;
			if (_actions is not null)
				_actions.Add("view.detach");
		}

		public void RaiseApply(WorkspaceDocumentReplaceRequest request)
			=> ApplyRequested?.Invoke(this, new ApplyRequestedEventArgs(request));
	}

	private sealed class TestFileSystem : IWorkspaceFileSystem
	{
		private readonly TextFileFormat _fileFormat = DefaultFormat;
		private readonly string _content;

		public TestFileSystem(string content)
		{
			_content = content;
		}

		public int ReadCount { get; private set; }

		public Task<WorkspaceFileReadResult>? PendingRead { get; set; }

		public TaskCompletionSource<object?> ReadStarted { get; private set; } =
			new(TaskCreationOptions.RunContinuationsAsynchronously);

		public void ResetReadStarted()
			=> ReadStarted = new(TaskCreationOptions.RunContinuationsAsynchronously);

		public int CaptureStampCount { get; private set; }

		public Queue<FileStamp> CapturedStamps { get; } = new();

		public async Task<WorkspaceFileReadResult> ReadAsync(string path, CancellationToken cancellationToken)
		{
			ReadCount++;
			ReadStarted.TrySetResult(null);
			if (PendingRead is not null)
				return await PendingRead.WaitAsync(cancellationToken);

			return WorkspaceFileReadResult.FromContent(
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

		public async Task<WorkspaceFileReplacementResult> WriteFileAsync(
			string destinationPath,
			ReadOnlyMemory<byte> content,
			FileStamp expectedStamp,
			CancellationToken cancellationToken)
		{
			ReplacementStarted.TrySetResult(null);
			if (PendingReplacement is not null)
				return await PendingReplacement.WaitAsync(cancellationToken);

			return new WorkspaceFileReplacementResult(
				WorkspaceFileReplacementOutcome.Replaced,
				new FileStamp(true, content.Length, DateTime.UnixEpoch, "written"));
		}

		public Task<WorkspaceFileMoveResult> MoveAsync(
			string sourcePath,
			string destinationPath,
			FileStamp expectedSourceStamp,
			CancellationToken cancellationToken)
			=> Task.FromResult(new WorkspaceFileMoveResult(
				WorkspaceFileMoveOutcome.Moved,
				expectedSourceStamp));

		public Task<WorkspaceFileMoveResult> MoveDirectoryAsync(
			string sourcePath,
			string destinationPath,
			CancellationToken cancellationToken)
			=> Task.FromResult(new WorkspaceFileMoveResult(WorkspaceFileMoveOutcome.Moved));

		public Task<WorkspaceFileDeleteResult>? PendingDelete { get; set; }

		public Task<WorkspaceFileReplacementResult>? PendingReplacement { get; set; }

		public TaskCompletionSource<object?> ReplacementStarted { get; } =
			new(TaskCreationOptions.RunContinuationsAsynchronously);

		public TaskCompletionSource<object?> DeleteStarted { get; } =
			new(TaskCreationOptions.RunContinuationsAsynchronously);

		public Task<WorkspaceFileDeleteResult> DeleteAsync(
			string path,
			FileStamp expectedStamp,
			CancellationToken cancellationToken)
		{
			DeleteStarted.TrySetResult(null);
			return PendingDelete?.WaitAsync(cancellationToken)
				?? Task.FromResult(new WorkspaceFileDeleteResult(WorkspaceFileDeleteOutcome.Deleted));
		}

		public Task<WorkspaceFileDeleteResult> DeleteDirectoryAsync(
			string path,
			CancellationToken cancellationToken)
			=> Task.FromResult(new WorkspaceFileDeleteResult(WorkspaceFileDeleteOutcome.Deleted));
	}

	private sealed class TrackingStore : IWorkspaceDocumentStore
	{
		private readonly List<string> _disposalOrder;
		private readonly WorkspaceDocumentSnapshot _snapshot;

		public TrackingStore(List<string> disposalOrder)
		{
			_disposalOrder = disposalOrder;
			_snapshot = new WorkspaceDocumentSnapshot(
				new WorkspaceDocumentKey(Guid.NewGuid()),
				TestPath("composition.lua"),
				"composition.lua",
				0,
				0,
				false,
				new StringTextSnapshot("initial", "composition.lua"),
				DefaultFormat,
				new FileStamp(true, 7, DateTime.UnixEpoch, "hash"));
		}

		public int DisposeCount { get; private set; }

		public Task<WorkspaceDocumentOpenResult> OpenAsync(
			string? filePath,
			WorkspaceDocumentOpenOptions options,
			CancellationToken cancellationToken = default)
			=> Task.FromResult(new WorkspaceDocumentOpenResult(WorkspaceDocumentOpenOutcome.Opened, _snapshot));

		public bool TryGetSnapshot(string? filePath, out WorkspaceDocumentSnapshot? snapshot)
		{
			snapshot = _snapshot;
			return true;
		}

		public IReadOnlyList<WorkspaceDocumentSnapshot> GetSnapshotsUnderDirectory(string? directoryPath)
			=> [_snapshot];

		public WorkspaceOptions Options => WorkspaceOptions.Default;

		public WorkspaceDocumentMutationResult Replace(WorkspaceDocumentReplaceRequest request)
			=> new(WorkspaceDocumentMutationOutcome.NoChange, request.Identity, _snapshot);

		public Task<WorkspaceDocumentCommitResult> CommitAsync(
			WorkspaceDocumentCommitRequest request,
			CancellationToken cancellationToken = default)
			=> Task.FromResult(new WorkspaceDocumentCommitResult(
				WorkspaceDocumentCommitOutcome.Committed,
				request.Identity,
				_snapshot));

		public Task<WorkspaceDocumentReloadResult> ReloadAsync(
			WorkspaceDocumentReloadRequest request,
			CancellationToken cancellationToken = default)
			=> Task.FromResult(new WorkspaceDocumentReloadResult(
				WorkspaceDocumentReloadOutcome.Unchanged,
				request.Identity,
				_snapshot));

		public Task<WorkspaceDocumentConflictResolutionResult> ResolveExternalConflictAsync(
			WorkspaceDocumentConflictResolutionRequest request,
			CancellationToken cancellationToken = default)
			=> throw new NotSupportedException();

		public WorkspaceDocumentMutationResult Discard(WorkspaceDocumentDiscardRequest request)
			=> new(WorkspaceDocumentMutationOutcome.NoChange, request.Identity, _snapshot);

		public Task<WorkspaceDocumentRenameResult> RenameAsync(
			WorkspaceDocumentRenameRequest request,
			CancellationToken cancellationToken = default)
			=> throw new NotSupportedException();

		public Task<WorkspaceDocumentSaveAsResult> SaveAsAsync(
			WorkspaceDocumentSaveAsRequest request,
			CancellationToken cancellationToken = default)
			=> throw new NotSupportedException();

		public Task<WorkspaceDocumentDeleteResult> DeleteAsync(
			WorkspaceDocumentDeleteRequest request,
			CancellationToken cancellationToken = default)
			=> throw new NotSupportedException();

		public Task<WorkspaceDocumentDirectoryRenameResult> RenameDirectoryAsync(
			WorkspaceDocumentDirectoryRenameRequest request,
			CancellationToken cancellationToken = default)
			=> throw new NotSupportedException();

		public Task<WorkspaceDocumentDirectoryDeleteResult> DeleteDirectoryAsync(
			WorkspaceDocumentDirectoryDeleteRequest request,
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