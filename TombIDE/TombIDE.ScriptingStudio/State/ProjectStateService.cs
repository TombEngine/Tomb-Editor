using Microsoft.Extensions.Logging;
using Nickelony.Toolkit.LocalPaths;
using Nickelony.Toolkit.WorkspaceState;
using System;
using System.IO;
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
/// A <c>.tide</c> folder can arrive inside someone else's archive, so its content is data, never a command: a restored path is accepted only when it lies below the
/// project root or the script folder (which may lie outside the root), is not a network path unless the project itself lives on a network share, and is not
/// inside <c>.tide</c> itself (plan T46).
/// </para>
/// </remarks>
internal sealed class ProjectStateService
{
	/// <summary>
	/// The name of the state subfolder inside <c>.tide</c>.
	/// </summary>
	public const string StateFolderName = "state";

	/// <summary>
	/// The name of the shareable settings file inside <c>.tide</c>, beside <c>state</c>.
	/// </summary>
	public const string SettingsFileName = "settings.json";

	/// <summary>
	/// The content of <c>.tide\.gitignore</c>: the machine-local state is not shared, the settings are.
	/// </summary>
	public const string IgnoreFileContent = "/state/\n";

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

	private int _writeFailureLogged;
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

		if (result.Outcome == WorkspaceStateReadOutcome.Failed && Interlocked.Exchange(ref _readFailureLogged, 1) == 0)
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

			case WorkspaceStateReadOutcome.Failed when result.Exception is JsonException:
				_logger.LogWarning(result.Exception, "The state file {File} in {Folder} is damaged or of another form; it is ignored and the next write replaces it.", fileName, StateFolderPath);

				return new ProjectStateRead<T>(ProjectStateReadOutcome.Damaged, null);

			default:
				_logger.LogWarning(result.Exception, "The state file {File} in {Folder} cannot be read ({Outcome}); it is left as it is.", fileName, StateFolderPath, result.Outcome);

				return new ProjectStateRead<T>(ProjectStateReadOutcome.Unreadable, null);
		}
	}

	/// <summary>
	/// Writes a state document, which creates <c>.tide</c> and <c>state\</c> with their marks when they do not exist.
	/// </summary>
	/// <typeparam name="T">The type of the document.</typeparam>
	/// <param name="fileName">The name of the file in <c>state\</c>.</param>
	/// <param name="document">The document.</param>
	/// <param name="cancellationToken">A token that cancels the write.</param>
	/// <returns><see langword="true"/> when the file is current; <see langword="false"/> when the write failed (logged once) or was canceled.</returns>
	public async Task<bool> WriteAsync<T>(string fileName, T document, CancellationToken cancellationToken = default)
		where T : class
	{
		WorkspaceStateWriteResult result = await _store.WriteAsync(fileName, document, GetTypeInfo<T>(), cancellationToken).ConfigureAwait(false);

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

	private static bool IsNetworkPath(string path)
		=> path.StartsWith(@"\\", StringComparison.Ordinal) || path.StartsWith("//", StringComparison.Ordinal);

	private static JsonTypeInfo<T> GetTypeInfo<T>()
		=> (JsonTypeInfo<T>)s_options.GetTypeInfo(typeof(T));
}
