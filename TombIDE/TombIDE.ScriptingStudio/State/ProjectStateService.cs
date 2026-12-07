using Microsoft.Extensions.Logging;
using Nickelony.Toolkit.LocalPaths;
using Nickelony.Toolkit.WorkspaceState;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using System.Threading;
using System.Threading.Tasks;
using TombLib.Scripting.State;

namespace TombIDE.ScriptingStudio.State;

/// <summary>
/// The one owner of the state folder of a project, <c>&lt;project root&gt;\.tide</c> (plan T46, T6): the machine-local <c>state\</c> files and the path of the
/// shareable <c>settings.json</c>, and the check that every restored path belongs to the project.
/// </summary>
/// <remarks>
/// <para>
/// Slices never build <c>.tide</c> paths and never read a state file themselves; they ask this service, so the rules live once. <c>state\</c> goes
/// through <see cref="WorkspaceStateStore"/>, whose first write creates the folder, gives <c>.tide</c> the Hidden attribute and writes
/// <c>.tide\.gitignore</c> with <c>/state/</c> once, never over a file that exists (a user's edit survives). The service never creates <c>state\</c> itself: the marks are
/// applied only by the write that creates it, and a folder that already exists is never marked. Creating the service touches no file.
/// </para>
/// <para>
/// A read-only project, a full disk or a file where the folder should be make a write fail as a result: it is logged once and the studio carries on without
/// persisted state. A state file that cannot be read is ignored and logged once, and the next write replaces it.
/// </para>
/// <para>
/// The writes never run on the thread that asks for them (the trace of 30 tab opens in phase 10 put 1.05 s of UI time into the atomic writer of the state files). A write is
/// queued and a writer on the thread pool takes the queue in order, one file at a time. A file that is written again while an older write of it still waits keeps only the newest
/// document, so a burst of changes costs one write, and the last document always wins. <see cref="FlushAsync"/> and the disposal of the service wait until the queue is empty,
/// so what was asked before the studio closes is on disk.
/// </para>
/// <para>
/// A <c>.tide</c> folder can arrive inside someone else's archive, so its content is data, never a command: a restored path is accepted only when it lies below the
/// project root or the script folder (which may lie outside the root), is not a network path unless the project itself lives on a network share, and is not
/// inside <c>.tide</c> itself (plan T46).
/// </para>
/// </remarks>
internal sealed class ProjectStateService : IAsyncDisposable
{
	/// <summary>
	/// The name of the state subfolder inside <c>.tide</c>.
	/// </summary>
	public const string StateFolderName = ProjectStateFolder.StateFolderName;

	/// <summary>
	/// The name of the shareable settings file inside <c>.tide</c>, beside <c>state</c>.
	/// </summary>
	public const string SettingsFileName = "settings.json";

	/// <summary>
	/// The content of <c>.tide\.gitignore</c>: the machine-local state is not shared, the settings are.
	/// </summary>
	public const string IgnoreFileContent = ProjectStateFolder.IgnoreFileContent;

	private static readonly JsonSerializerOptions s_options = new()
	{
		WriteIndented = true,
		// Hand-edited and shareable files read best in camel case, and a hand edit may spell a name either way.
		PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
		PropertyNameCaseInsensitive = true,
		TypeInfoResolver = new DefaultJsonTypeInfoResolver()
	};

	private readonly WorkspaceStateStore _store;
	private readonly ILogger _logger;
	private readonly string _root;
	private readonly string _scriptFolder;

	private readonly object _gate = new();
	private readonly Dictionary<string, List<WriteRequest>> _pending = new(StringComparer.OrdinalIgnoreCase);
	private readonly Queue<string> _order = new();

	private Task _writer = Task.CompletedTask;
	private bool _isWriting;
	private bool _isDisposed;
	private int _writeFailureLogged;
	private int _writeExceptionLogged;
	private int _readFailureLogged;

	/// <summary>
	/// Initializes a new instance of the <see cref="ProjectStateService"/> class; no file is touched.
	/// </summary>
	/// <param name="projectRoot">The full path of the project root.</param>
	/// <param name="scriptFolder">The full path of the script folder, which can lie outside the root or be the root.</param>
	/// <param name="logger">The logger.</param>
	public ProjectStateService(string projectRoot, string scriptFolder, ILogger logger)
	{
		ArgumentException.ThrowIfNullOrWhiteSpace(projectRoot);
		ArgumentException.ThrowIfNullOrWhiteSpace(scriptFolder);
		ArgumentNullException.ThrowIfNull(logger);

		_root = LocalPath.Normalize(projectRoot);
		_scriptFolder = LocalPath.Normalize(scriptFolder);
		_logger = logger;

		StateFolderPath = Path.Combine(ProjectStateFolder.GetPath(_root), StateFolderName);
		SettingsFilePath = Path.Combine(ProjectStateFolder.GetPath(_root), SettingsFileName);

		_store = new WorkspaceStateStore(
			_root,
			StateFolderPath,
			LocalPathComparisonPolicy.CaseInsensitive,
			new WorkspaceStateStoreOptions
			{
				HideFolder = true,
				IgnoreFileContent = IgnoreFileContent,
				ContainerFolderName = ProjectStateFolder.Name
			});
	}

	/// <summary>
	/// Gets the path of the machine-local state folder, <c>.tide\state</c>.
	/// </summary>
	public string StateFolderPath { get; }

	/// <summary>
	/// Gets the path of the shareable settings file, <c>.tide\settings.json</c>, beside <c>state\</c>.
	/// </summary>
	public string SettingsFilePath { get; }

	/// <summary>
	/// Gets the state store of the project, for the library services that keep their own state file in <c>state\</c> (the bookmarks).
	/// </summary>
	public WorkspaceStateStore Store => _store;

	/// <summary>
	/// Reads a state document.
	/// </summary>
	/// <typeparam name="T">The type of the document.</typeparam>
	/// <param name="fileName">The name of the file in <c>state\</c>, such as <c>tabs.json</c>.</param>
	/// <param name="cancellationToken">A token that cancels the read.</param>
	/// <returns>The document, or <see langword="null"/> when the file is missing or cannot be read (logged once).</returns>
	public async Task<T?> ReadAsync<T>(string fileName, CancellationToken cancellationToken = default)
		where T : class
	{
		WorkspaceStateReadResult<T> result = await _store.ReadAsync(fileName, GetTypeInfo<T>(), cancellationToken).ConfigureAwait(false);

		if (result.Outcome == WorkspaceStateReadOutcome.Read)
			return result.Value;

		if (result.Outcome is WorkspaceStateReadOutcome.Failed or WorkspaceStateReadOutcome.Undecodable && Interlocked.Exchange(ref _readFailureLogged, 1) == 0)
			_logger.LogWarning(result.Exception, "The state file {File} in {Folder} cannot be read; it is ignored and the next write replaces it.", fileName, StateFolderPath);

		return null;
	}

	/// <summary>
	/// Reads a state document and says why there is none: no file, a file whose text does not decode (damaged or of a form this version does not
	/// know, which the next write may replace), or a file that could not be read at all (which is never written over).
	/// </summary>
	/// <typeparam name="T">The type of the document.</typeparam>
	/// <param name="fileName">The name of the file in <c>state\</c>, such as <c>layout.json</c>.</param>
	/// <param name="cancellationToken">A token that cancels the read.</param>
	/// <returns>The outcome and, for <see cref="ProjectStateReadOutcome.Read"/>, the document.</returns>
	public async Task<ProjectStateRead<T>> ReadStateAsync<T>(string fileName, CancellationToken cancellationToken = default)
		where T : class
	{
		WorkspaceStateReadResult<T> result = await _store.ReadAsync(fileName, GetTypeInfo<T>(), cancellationToken).ConfigureAwait(false);

		switch (result.Outcome)
		{
			case WorkspaceStateReadOutcome.Read when result.Value is not null:
				return new ProjectStateRead<T>(ProjectStateReadOutcome.Read, result.Value);

			case WorkspaceStateReadOutcome.Missing:
				return new ProjectStateRead<T>(ProjectStateReadOutcome.Missing, null);

			case WorkspaceStateReadOutcome.Undecodable:
				_logger.LogWarning(result.Exception, "The state file {File} in {Folder} is damaged or of another form; it is ignored and the next write replaces it.", fileName, StateFolderPath);

				return new ProjectStateRead<T>(ProjectStateReadOutcome.Damaged, null);

			default:
				_logger.LogWarning(result.Exception, "The state file {File} in {Folder} cannot be read ({Outcome}); it is left as it is.", fileName, StateFolderPath, result.Outcome);

				return new ProjectStateRead<T>(ProjectStateReadOutcome.Unreadable, null);
		}
	}

	/// <summary>
	/// Writes a state document, which creates <c>.tide</c> and <c>state\</c> with their marks when they do not exist. The file work runs on the thread pool, in the order of the calls.
	/// </summary>
	/// <typeparam name="T">The type of the document.</typeparam>
	/// <param name="fileName">The name of the file in <c>state\</c>.</param>
	/// <param name="document">The document. It is serialized on the thread pool, so the caller must not change it after the call.</param>
	/// <param name="cancellationToken">A token that cancels the write while it waits in the queue; a write that has started is not interrupted.</param>
	/// <returns>
	/// A task that completes when the file is current: <see langword="true"/> when it is (a newer document of the same file that was queued meanwhile counts), <see langword="false"/>
	/// when the write failed (logged once) or was canceled.
	/// </returns>
	public Task<bool> WriteAsync<T>(string fileName, T document, CancellationToken cancellationToken = default)
		where T : class
	{
		if (cancellationToken.IsCancellationRequested)
			return Task.FromResult(false);

		var request = new WriteRequest(token => _store.WriteAsync(fileName, document, GetTypeInfo<T>(), token), cancellationToken);

		lock (_gate)
		{
			// The scope that owns the service is gone, and so may be the folder of the project (a test deletes it): a late write is dropped, not started behind the disposal.
			if (_isDisposed)
				return Task.FromResult(false);

			if (!_pending.TryGetValue(fileName, out List<WriteRequest>? requests))
			{
				requests = [];
				_pending[fileName] = requests;
				_order.Enqueue(fileName);
			}

			requests.Add(request);

			if (!_isWriting)
			{
				_isWriting = true;
				_writer = Task.Run(WriteQueueAsync);
			}
		}

		return request.Completion.Task;
	}

	/// <summary>
	/// Waits until every write that was asked for is on disk (or has failed).
	/// </summary>
	/// <returns>A task that completes when the queue of the writes is empty.</returns>
	public Task FlushAsync()
	{
		lock (_gate)
			return _writer;
	}

	/// <summary>
	/// Waits until every write that was asked for is on disk, and refuses the writes that are asked for after that.
	/// </summary>
	/// <returns>A task that completes when the queue of the writes is empty.</returns>
	public async ValueTask DisposeAsync()
	{
		// The disposal resumes on the context of its caller: the container disposes the services after this one on whatever thread this method completes on, and some of them belong
		// to the UI thread.
		await FlushAsync().ConfigureAwait(true);

		lock (_gate)
			_isDisposed = true;

		// A write that was queued between the first wait and the flag.
		await FlushAsync().ConfigureAwait(true);
	}

	/// <summary>
	/// Maps the path of a file to the key that a state document stores: relative to the project root with slashes when it lies below the root, else the full path.
	/// </summary>
	/// <param name="fullPath">The full path of a file.</param>
	/// <param name="key">The key.</param>
	/// <returns><see langword="true"/> when the path can be keyed and may be stored (it belongs to the project).</returns>
	public bool TryGetKey(string? fullPath, out string key)
	{
		key = string.Empty;

		return fullPath is not null && IsAllowed(fullPath) && _store.TryGetKey(fullPath, out key);
	}

	/// <summary>
	/// Maps a key of a state document back to a full path, but only for a path that belongs to the project.
	/// </summary>
	/// <param name="key">The key from a state file, which anyone can have edited.</param>
	/// <param name="fullPath">The full path.</param>
	/// <returns>
	/// <see langword="true"/> when the key names a file below the project root or the script folder; <see langword="false"/> for a key that leaves the root
	/// (<c>..\..\x</c>), a full path elsewhere, a network path, a path inside <c>.tide</c> and a key that is not a path.
	/// </returns>
	public bool TryResolveKey(string? key, out string fullPath)
	{
		fullPath = string.Empty;

		if (!_store.TryGetFilePath(key, out string candidate) || !IsAllowed(candidate))
			return false;

		fullPath = candidate;

		return true;
	}

	/// <summary>
	/// Determines whether a path may be restored: it lies below the project root or the script folder and is outside <c>.tide</c>, and it is a local path
	/// unless the project root or the script folder is itself on a network share (then the share is the project's own place).
	/// </summary>
	/// <param name="fullPath">A full path.</param>
	/// <returns><see langword="true"/> when the studio may open or expand it.</returns>
	public bool IsAllowed(string fullPath)
	{
		if (!LocalPath.TryNormalize(fullPath, out string normalized))
			return false;

		// A network path that leaves a local project (a key that was edited to point at a share) is refused; below a project that lives on a share it is the
		// project's own file, and refusing it would restore nothing, drafts included.
		if (IsNetworkPath(normalized) && !IsNetworkPath(_root) && !IsNetworkPath(_scriptFolder))
			return false;

		LocalPathComparisonPolicy comparison = LocalPathComparisonPolicy.CaseInsensitive;

		bool belongs = LocalPath.IsFolderOrDescendant(normalized, _root, comparison) || LocalPath.IsFolderOrDescendant(normalized, _scriptFolder, comparison);

		return belongs && !ProjectStateFolder.IsInStateFolder(normalized, _root);
	}

	// The writer: takes the files in the order that they were first asked for, writes the newest document of each and answers every request that waited for it.
	private async Task WriteQueueAsync()
	{
		List<WriteRequest> batch = [];

		try
		{
			while (true)
			{
				lock (_gate)
				{
					if (_order.Count == 0)
					{
						_isWriting = false;

						return;
					}

					string fileName = _order.Dequeue();

					batch = _pending[fileName];
					_ = _pending.Remove(fileName);
				}

				await WriteBatchAsync(batch).ConfigureAwait(false);
			}
		}
		catch
		{
			// An exception that the batch did not take (it ends the writer): the writer is marked as stopped, so the next write starts a new one instead of queueing for ever, and the
			// requests that waited for this batch are not left waiting.
			lock (_gate)
				_isWriting = false;

			foreach (WriteRequest request in batch)
				_ = request.Completion.TrySetCanceled();

			throw;
		}
	}

	private async Task WriteBatchAsync(List<WriteRequest> batch)
	{
		WriteRequest? newest = batch.LastOrDefault(static request => !request.Token.IsCancellationRequested);

		try
		{
			bool written = newest is not null && await WriteCoreAsync(newest).ConfigureAwait(false);

			foreach (WriteRequest request in batch)
				_ = request.Completion.TrySetResult(written && !request.Token.IsCancellationRequested);
		}
		catch (Exception exception) when (exception is not OutOfMemoryException)
		{
			// A document that cannot be written (it cannot be serialized, say) fails the requests that waited for it, and the files behind it are still written. A caller that
			// does not await its write (the timers of the panes) would never see the exception, so it is logged here, once at Warning and then at Debug.
			if (Interlocked.Exchange(ref _writeExceptionLogged, 1) == 0)
				_logger.LogWarning(exception, "A project state document could not be written to {Folder}; the studio carries on without it.", StateFolderPath);
			else
				_logger.LogDebug(exception, "A project state document could not be written to {Folder}.", StateFolderPath);

			foreach (WriteRequest request in batch)
				_ = request.Completion.TrySetException(exception);
		}
	}

	private async Task<bool> WriteCoreAsync(WriteRequest request)
	{
		WorkspaceStateWriteResult result = await request.Write(CancellationToken.None).ConfigureAwait(false);

		switch (result.Outcome)
		{
			case WorkspaceStateWriteOutcome.Written or WorkspaceStateWriteOutcome.Unchanged:
				return true;

			case WorkspaceStateWriteOutcome.Canceled:
				return false;

			default:
				if (Interlocked.Exchange(ref _writeFailureLogged, 1) == 0)
					_logger.LogWarning(result.Exception, "The project state cannot be saved to {Folder} ({Outcome}); the studio carries on without it.", StateFolderPath, result.Outcome);

				return false;
		}
	}

	private static bool IsNetworkPath(string path)
		=> path.StartsWith(@"\\", StringComparison.Ordinal) || path.StartsWith("//", StringComparison.Ordinal);

	private static JsonTypeInfo<T> GetTypeInfo<T>()
		=> (JsonTypeInfo<T>)s_options.GetTypeInfo(typeof(T));

	// A write that waits in the queue: how to write its document, the token that cancels it before it starts, and the task that the caller awaits.
	private sealed class WriteRequest(Func<CancellationToken, Task<WorkspaceStateWriteResult>> write, CancellationToken token)
	{
		public Func<CancellationToken, Task<WorkspaceStateWriteResult>> Write { get; } = write;

		public CancellationToken Token { get; } = token;

		public TaskCompletionSource<bool> Completion { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
	}
}
