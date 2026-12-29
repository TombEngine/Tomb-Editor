using Microsoft.Extensions.Logging;
using Nickelony.CodeKit.Documents;
using Nickelony.CodeKit.Documents.FileSystem;
using Nickelony.CodeKit.Documents.Reloading;
using Nickelony.CodeKit.Documents.Views.Coordination;
using Nickelony.Toolkit.AsyncCoordination.Callbacks;
using Nickelony.Toolkit.AsyncCoordination.Threading;
using Nickelony.Toolkit.FileWatching;
using Nickelony.Toolkit.LocalPaths;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.ScriptingStudio.Hosting;
using TombLib.Scripting.State;

namespace TombIDE.ScriptingStudio.Documents;

/// <summary>
/// Follows the files of the script folder on disk: a document whose file another program changed is reloaded, and a document that
/// has unsaved text asks what should win; the files that changed are also reported to the parts of the studio that read project files.
/// </summary>
/// <remarks>
/// <para>
/// A <see cref="FileWatchSupervisor"/> watches the script folder (the folder WinForms watched; the explorer and the quick open list it too) and
/// replays what a failed watcher missed. <c>.tide</c> is never reported (the studio writes its own state there, and the folder can lie below
/// the script folder when that is the project root). The dispatch queues the changed paths on a <see cref="FileReloadCoordinator{TDecision}"/> and
/// starts a pass without awaiting it, because a prompt would stall the watcher and a failing pass would count as a failed dispatch.
/// </para>
/// <para>
/// A document without unsaved text is reloaded at once (the editors follow through the coordinator) and the status of its undo history is kept by
/// the library. A document with unsaved text whose file changed is a conflict: the user chooses to reload from disk (the unsaved text is dropped),
/// to keep their version (the file is overwritten with it), or to decide later (nothing changes; a save then meets the conflict). The question
/// waits until the main window of TombIDE is in the foreground, as WinForms deferred its reload prompt, so it never opens over another program.
/// </para>
/// <para>
/// A startup step that starts the watcher, and a stop step that ends it and the pass in progress.
/// </para>
/// </remarks>
internal sealed class DocumentReloadService : IStudioStartupStep, IStudioStopStep, IDisposable
{
	private static readonly FileWatchSpecification[] s_everything = [new FileWatchSpecification("*", IncludeSubdirectories: true)];

	private readonly DocumentSession _documents;
	private readonly ScriptEditing _editing;
	private readonly IScriptingStudioProjectSource _source;
	private readonly ProjectScope _scope;
	private readonly IReadOnlyList<IProjectFilesListener> _listeners;
	private readonly DocumentPrompts _prompts;
	private readonly StudioDocumentOptions _options;
	private readonly IUiDispatcher _dispatcher;
	private readonly IDocumentFileSystem _fileSystem;
	private readonly ILogger _logger;
	private readonly ILoggerFactory _loggers;
	private readonly FileReloadCoordinator<DocumentConflictResolutionMode?> _reloads;
	private readonly CancellationTokenSource _lifetime = new();
	private readonly List<TaskCompletionSource> _focusWaiters = [];

	private FileWatchSupervisor? _supervisor;
	// Written by the watcher thread (the dispatch), read by the UI thread (the stop step, the tests).
	private volatile Task _lastPass = Task.CompletedTask;
	private bool _isMainWindowFocused = true;
	private readonly ConcurrentDictionary<string, byte> _dispatchedPaths = new(StringComparer.OrdinalIgnoreCase);
	private int _restoredDraftQuestionsOpen;
	private volatile bool _isStopped;
	private volatile bool _hasReportedFailure;
	private bool _isDisposed;

	/// <summary>
	/// Initializes a new instance of the <see cref="DocumentReloadService"/> class.
	/// </summary>
	/// <param name="documents">The documents whose files are followed.</param>
	/// <param name="editing">The edits of script files, which a reload waits for.</param>
	/// <param name="source">The project, which names the script folder.</param>
	/// <param name="scope">The project scope, which tells whether the main window is in the foreground.</param>
	/// <param name="listeners">The parts of the studio that read project files and are told what changed.</param>
	/// <param name="prompts">The questions of the documents.</param>
	/// <param name="options">The delays of the documents slice.</param>
	/// <param name="dispatcher">The UI dispatcher.</param>
	/// <param name="fileSystem">The files of the documents.</param>
	/// <param name="loggers">The logger factory.</param>
	public DocumentReloadService(
		DocumentSession documents,
		ScriptEditing editing,
		IScriptingStudioProjectSource source,
		ProjectScope scope,
		IEnumerable<IProjectFilesListener> listeners,
		DocumentPrompts prompts,
		StudioDocumentOptions options,
		IUiDispatcher dispatcher,
		IDocumentFileSystem fileSystem,
		ILoggerFactory loggers)
	{
		_documents = documents;
		_editing = editing;
		_source = source;
		_scope = scope;
		_listeners = [.. listeners];
		_prompts = prompts;
		_options = options;
		_dispatcher = dispatcher;
		_fileSystem = fileSystem;
		_loggers = loggers;
		_logger = loggers.CreateLogger<DocumentReloadService>();

		FileReloadHooks<DocumentConflictResolutionMode?> hooks = DocumentViewReloadHooksFactory.Create(
			documents.Coordinator,
			dispatcher,
			DecideConflictAsync,
			new DocumentViewReloadReportHooks
			{
				ReportReloadFailureAsync = ReportFailureAsync,
				ReportReloadedAsync = ReportReloadedAsync,
				ReportResolutionAsync = ReportResolutionAsync
			});

		_reloads = new FileReloadCoordinator<DocumentConflictResolutionMode?>(
			documents.Store,
			new FileReloadHooks<DocumentConflictResolutionMode?>
			{
				ReloadDocumentAsync = (path, cancellationToken) => ReloadChangedAsync(path, hooks.ReloadDocumentAsync, cancellationToken),
				DecideConflictAsync = hooks.DecideConflictAsync,
				ResolveConflictAsync = hooks.ResolveConflictAsync,
				ReportReloadFailureAsync = hooks.ReportReloadFailureAsync,
				ReportResolutionAsync = hooks.ReportResolutionAsync,
				ReportPassFaultAsync = hooks.ReportPassFaultAsync
			});

		scope.MainWindowFocusChanged += HandleMainWindowFocusChanged;
	}

	/// <summary>
	/// Gets a value indicating whether the watcher of the script folder is running.
	/// </summary>
	public bool IsWatching => _supervisor?.IsWatcherActive == true;

	/// <summary>
	/// Tells whether a change of a file was dispatched, for the tests: the watcher reports a rename as one change only for a file whose creation it dispatched already, so a test that renames
	/// a file waits for exactly this.
	/// </summary>
	/// <param name="path">The full path of the file.</param>
	/// <returns><see langword="true"/> when a batch that the watcher dispatched named the file.</returns>
	internal bool HasDispatched(string path)
		=> _dispatchedPaths.ContainsKey(path);

	/// <summary>
	/// Gets the task of the reload pass that ran last, for the tests and the stop step.
	/// </summary>
	public Task LastPass => _lastPass;

	/// <summary>
	/// Gets or sets how a pass waits before it looks at changed files again; a test passes a function that counts the waits.
	/// </summary>
	internal Func<TimeSpan, CancellationToken, Task> Wait { get; set; } = Task.Delay;

	/// <summary>
	/// Gets the number of questions that wait for the main window to come back to the foreground, for the tests: a test that expects no question while
	/// the window is away waits for the pass to reach this wait first.
	/// </summary>
	internal int QuestionsWaitingForTheMainWindow => _focusWaiters.Count;

	/// <summary>
	/// Gets the number of restored drafts whose question has not finished, for the tests.
	/// </summary>
	internal int RestoredDraftQuestionsOpen => Volatile.Read(ref _restoredDraftQuestionsOpen);

	/// <inheritdoc/>
	public StudioStage Stage => StudioStage.Services;

	/// <inheritdoc/>
	public async Task StartAsync(CancellationToken cancellationToken)
	{
		string folder = _source.ScriptFolder;

		if (string.IsNullOrWhiteSpace(folder))
		{
			_logger.LogWarning("The project has no script folder, so changes of its files on disk are not followed.");

			return;
		}

		// A folder that is missing, at the start or later, is reported once by the supervisor (RootUnavailable), so no check of the folder is made here.

		_supervisor = new FileWatchSupervisor(
			new FileWatchSupervisorRequest(
				RootFolderPath: LocalPath.Normalize(folder),
				DisplayName: "Scripting Studio",
				WatchSpecifications: s_everything,
				FileWatcherFactory: null,
				FileSnapshotTrackerFactory: null,
				RootRetryInterval: _options.WatchRootRetry,
				TimeProvider: null,
				WatcherOptions: new FileWatcherOptions { DispatchDebounceDelay = _options.WatchDebounce, MaxLockedFileWait = TimeSpan.FromSeconds(2), ReportRenames = true }),
			new FileWatchSupervisorHooks
			{
				IsEnabled = () => true,
				IsDisposed = () => _isStopped,
				ReportFailure = failure =>
				{
					_hasReportedFailure = true;
					_logger.LogWarning("The script folder {Folder} is not watched ({Code}), so changes of its files on disk are not followed.", failure.RootFolderPath, failure.Code);
				},
				DispatchAsync = DispatchAsync,
				ObserveBackgroundTask = (task, description) => _ = TaskFaultObserver.ObserveAsync(task, exception => _logger.LogWarning(exception, "The file watcher task {Description} failed.", description))
			},
			_loggers.CreateLogger<FileWatchSupervisor>());

		// The start ends with the studio (its own lifetime) and with the token of the startup (the studio is told to stop).
		using CancellationTokenSource starting = CancellationTokenSource.CreateLinkedTokenSource(_lifetime.Token, cancellationToken);

		await _supervisor.EnsureWatcherStartedAsync(starting.Token).ConfigureAwait(true);

		// A watcher that did not start and was reported by the supervisor is told once; one that failed without a report is told here.
		if (!_supervisor.IsWatcherActive && !_hasReportedFailure)
			_logger.LogWarning("The script folder {Folder} could not be watched, so changes of its files on disk are not followed.", folder);
	}

	/// <inheritdoc/>
	public async Task StopAsync(CancellationToken cancellationToken)
	{
		_isStopped = true;
		_scope.MainWindowFocusChanged -= HandleMainWindowFocusChanged;

		_supervisor?.Dispose();
		_supervisor = null;

		// The pass in progress (a prompt that waits for the focus, or the box itself) is ended, so a stop never waits for the user.
		await _lifetime.CancelAsync().ConfigureAwait(true);

		try
		{
			await _lastPass.ConfigureAwait(true);
		}
		catch (OperationCanceledException)
		{
			// The pass stopped with the studio; its queue stays.
		}
		catch (Exception exception) when (exception is not OutOfMemoryException)
		{
			_logger.LogWarning(exception, "The last reload pass failed.");
		}
	}

	/// <inheritdoc/>
	public void Dispose()
	{
		// The scope disposes the instance once for every service that names it.
		if (_isDisposed)
			return;

		_isDisposed = true;
		_isStopped = true;
		_scope.MainWindowFocusChanged -= HandleMainWindowFocusChanged;
		_supervisor?.Dispose();
		_supervisor = null;
		_lifetime.Cancel();
		_lifetime.Dispose();
	}

	/// <summary>
	/// Asks what should win for a document whose draft was restored over a file that changed on disk while the studio was closed. The restored text is
	/// kept unless the user chooses the file. Never throws and never holds up the caller's start.
	/// </summary>
	/// <param name="documentUri">The document that opened dirty with its draft text.</param>
	/// <returns>A task that completes when the question was answered (or could not be asked).</returns>
	/// <remarks>
	/// The watcher saw no change (it was not running when the file changed), and the store read the changed file when it opened the document, so no
	/// conflict is recorded: saving the restored text would overwrite the other change without a word. The question says so, and the answer is the
	/// user's.
	/// </remarks>
	public async Task ResolveRestoredDraftAsync(DocumentUri documentUri)
	{
		_ = Interlocked.Increment(ref _restoredDraftQuestionsOpen);

		try
		{
			await WaitForMainWindowAsync(_lifetime.Token).ConfigureAwait(true);

			if (_isStopped || !_documents.IsModified(documentUri))
				return;

			if (!await _prompts.AskRestoredDraftAsync(_documents.NameOf(documentUri), _lifetime.Token).ConfigureAwait(true))
				_ = await _documents.DiscardAsync(documentUri, _lifetime.Token).ConfigureAwait(true);
		}
		catch (OperationCanceledException)
		{
			// The studio stopped: the text stays, as unsaved text, and its draft stays with it.
		}
		catch (Exception exception) when (exception is not OutOfMemoryException)
		{
			_logger.LogWarning(exception, "The question about the restored draft of {Document} failed.", documentUri);
		}
		finally
		{
			_ = Interlocked.Decrement(ref _restoredDraftQuestionsOpen);
		}
	}

	private Task DispatchAsync(FileWatchSupervisor supervisor, FileChangeBatch batch, CancellationToken cancellationToken)
	{
		if (_isStopped)
			return Task.CompletedTask;

		string root = _source.ProjectRoot;
		FileChange[] relevant = [.. batch.Changes.Where(change => !ProjectStateFolder.IsInStateFolder(change.FilePath, root))];

		if (relevant.Length > 0)
		{
			// The names are kept for the tests that wait for the dispatch of a file; the set stays small in a long session.
			if (_dispatchedPaths.Count > 1024)
				_dispatchedPaths.Clear();

			foreach (FileChange dispatched in relevant)
				_dispatchedPaths[dispatched.FilePath] = 0;

			// A rename that the watcher paired moves the tabs of the old file; a rename that it could not pair arrives as a delete and a create, and the tab keeps its text and its old path.
			List<(string Old, string New)> renames = [];
			List<FileChange> queued = [];

			foreach (FileChange change in relevant)
			{
				if (change is { Kind: FileChangeKind.Renamed, OldFilePath: { } oldPath })
				{
					renames.Add((oldPath, change.FilePath));

					// A rename onto a file that is open is the save of a program that writes a temporary file and renames it: that file reloads, and its tab stays.
					if (_documents.Store.TryGetSnapshot(DocumentUri.FromLocalPath(change.FilePath), out _))
						queued.Add(new FileChange(change.FilePath, FileChangeKind.Changed));
				}
				else
				{
					queued.Add(change);
				}
			}

			// The passes run one after the other, so a chain of renames (A to B, then B to C) finds its tab where the last pass left it.
			_lastPass = RunPassAsync(_lastPass, renames, queued);

			string[] paths = [.. relevant.Select(static change => change.FilePath), .. renames.Select(static pair => pair.Old)];

			// Every path is told to the parts that read project files.
			_dispatcher.Post(() => NotifyListeners(paths));
		}

		// The recovery of a failed watcher replays what this snapshot lacks, which includes the folders the studio ignores.
		supervisor.ApplyTrackedChanges(batch.Changes);

		return Task.CompletedTask;
	}

	private void NotifyListeners(IReadOnlyList<string> paths)
	{
		if (_isStopped)
			return;

		foreach (IProjectFilesListener listener in _listeners)
		{
			try
			{
				listener.OnFilesChanged(paths);
			}
			catch (Exception exception) when (exception is not OutOfMemoryException)
			{
				_logger.LogWarning(exception, "{Listener} failed to follow {Count} changed file(s).", listener.GetType().Name, paths.Count);
			}
		}
	}

	private async Task RunPassAsync(Task previous, IReadOnlyList<(string Old, string New)> renames, IReadOnlyList<FileChange> changes)
	{
		await previous.ConfigureAwait(false);

		try
		{
			foreach ((string oldPath, string newPath) in renames)
			{
				// FollowRenameAsync leaves a rename onto an open file alone; the file reloads from the queue.
				Task<bool> follow = await _dispatcher.InvokeAsync(() => _documents.FollowRenameAsync(oldPath, newPath, _lifetime.Token)).ConfigureAwait(false);

				_ = await follow.ConfigureAwait(false);
			}

			if (changes.Count > 0)
			{
				await WaitForOwnWritesAsync(changes, _lifetime.Token).ConfigureAwait(false);

				// A deleted file has no text to read again, and the queue leaves it out.
				_reloads.QueueFileChanges(new FileChangeBatch(changes));
			}

			await _reloads.ProcessQueuedFilesAsync(_lifetime.Token).ConfigureAwait(false);
		}
		catch (OperationCanceledException)
		{
			// The studio stopped: the pass ends with its queue intact.
		}
		catch (Exception exception) when (exception is not OutOfMemoryException)
		{
			_logger.LogWarning(exception, "A reload pass failed.");
		}
	}

	// The watcher also tells of the files that the studio has written itself. A reload holds the document while it reads the file, and an undo of files that comes just then fails, so the
	// file is only looked at first, and nothing is held for one that is as the studio knows it. The watcher tells again of whatever another program writes after the look.
	private async Task<DocumentReloadResult> ReloadChangedAsync(string path, Func<string, CancellationToken, Task<DocumentReloadResult>> reloadAsync, CancellationToken cancellationToken)
	{
		// An edit that fails is taken back in the texts that it left. One that is read again in the middle of that would be written over, with what another program had put into the file.
		await _editing.WaitAsync(cancellationToken).ConfigureAwait(false);

		return await FindUnchangedAsync(path, cancellationToken).ConfigureAwait(false) ?? await reloadAsync(path, cancellationToken).ConfigureAwait(false);
	}

	// The studio can be writing a file at this moment, and the document knows the new state of it only after that. One wait is enough for all files of a pass, because each is looked at again
	// after it.
	private async Task WaitForOwnWritesAsync(IReadOnlyList<FileChange> changes, CancellationToken cancellationToken)
	{
		HashSet<string> open = _documents.Store.GetSnapshots().Select(static snapshot => snapshot.DocumentUri.LocalPath).OfType<string>().ToHashSet(StringComparer.OrdinalIgnoreCase);

		foreach (FileChange change in changes.Where(change => change.Kind != FileChangeKind.Deleted && open.Contains(change.FilePath)))
		{
			if (await FindUnchangedAsync(change.FilePath, cancellationToken).ConfigureAwait(false) is not null)
				continue;

			await Wait(StoreRetries.Delay, cancellationToken).ConfigureAwait(false);

			return;
		}
	}

	// The answer of a reload that has nothing to read, or null when the file is another one than the document knows, or cannot be looked at.
	private async Task<DocumentReloadResult?> FindUnchangedAsync(string path, CancellationToken cancellationToken)
	{
		if (!_documents.Store.TryGetSnapshot(DocumentUri.FromLocalPath(path), out DocumentSnapshot? snapshot))
			return null;

		try
		{
			FileStamp stamp = await _fileSystem.CaptureStampAsync(path, cancellationToken).ConfigureAwait(false);

			return stamp == snapshot.OnDiskStamp ? new DocumentReloadResult(DocumentReloadOutcome.Unchanged, snapshot.Identity, snapshot, stamp) : null;
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			return null;
		}
	}

	// What the studio does when the user's choice lands, on the UI thread: reload dropped the unsaved text (its draft must not come back), keep wrote the file.
	private Task ReportResolutionAsync(DocumentConflictResolutionResult resolved, CancellationToken cancellationToken)
	{
		DocumentUri documentUri = resolved.RequestedIdentity.DocumentUri;

		switch (resolved.Outcome)
		{
			case DocumentConflictResolutionOutcome.ResolvedWithDisk:
				_documents.NotifyTextDropped(documentUri);
				break;

			case DocumentConflictResolutionOutcome.ResolvedWithLogical:
				_documents.NotifySaved(documentUri, DocumentSaveOrigin.User);
				break;
		}

		return Task.CompletedTask;
	}

	private async Task<DocumentConflictResolutionMode?> DecideConflictAsync(DocumentReloadResult conflict, CancellationToken cancellationToken)
	{
		// The question waits for the window the user is looking at.
		await WaitForMainWindowAsync(cancellationToken).ConfigureAwait(true);

		DocumentUri documentUri = conflict.RequestedIdentity.DocumentUri;

		// The user may have saved or dropped the text while the question waited.
		if (!_documents.IsModified(documentUri))
			return null;

		return await _prompts.AskExternalChangeAsync(_documents.NameOf(documentUri), cancellationToken).ConfigureAwait(true);
	}

	private Task ReportFailureAsync(DocumentReloadResult result, CancellationToken cancellationToken)
	{
		_logger.LogWarning("The document {Document} was not reloaded after its file changed on disk: {Outcome}.", result.RequestedIdentity.DocumentUri, result.Outcome);

		return Task.CompletedTask;
	}

	private Task ReportReloadedAsync(DocumentSnapshot before, DocumentSnapshot after, CancellationToken cancellationToken)
	{
		_logger.LogInformation("The document {Document} was reloaded because its file changed on disk.", after.DocumentUri);

		return Task.CompletedTask;
	}

	private Task WaitForMainWindowAsync(CancellationToken cancellationToken)
	{
		if (_isMainWindowFocused)
			return Task.CompletedTask;

		var waiter = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

		_focusWaiters.Add(waiter);

		return waiter.Task.WaitAsync(cancellationToken);
	}

	private void HandleMainWindowFocusChanged(object? sender, bool isFocused)
	{
		_isMainWindowFocused = isFocused;

		if (!isFocused)
			return;

		TaskCompletionSource[] waiting = [.. _focusWaiters];

		_focusWaiters.Clear();

		foreach (TaskCompletionSource waiter in waiting)
			_ = waiter.TrySetResult();
	}
}
