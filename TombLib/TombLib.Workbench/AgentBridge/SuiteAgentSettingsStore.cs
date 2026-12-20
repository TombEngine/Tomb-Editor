using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Nickelony.Toolkit.Settings;

namespace TombLib.Workbench.AgentBridge;

/// <summary>
/// The one settings file of the agents for the whole suite: the master switch, the auto mode and the command choices of every tool, by tool id. Every tool of the suite
/// reads and writes it, so the AI agents page of TombIDE can list and switch all of them.
/// </summary>
/// <remarks>
/// <para>
/// The file lives with the user data of the Windows account (the shared folder of the suite), never in the folder of an installation, so a portable or zipped copy of the
/// suite cannot arrive with an agent turned on. Everything is off until the user turns it on.
/// </para>
/// <para>
/// The file is the truth, and the checks fail closed. <see cref="ReadSwitch"/> reads it fresh from the disk, without the cache of this process, and only a file that
/// clearly says on is on: a file that is in use, damaged or of a newer version is <see cref="AgentSwitchState.Unreadable"/>. The bridge reads it before it asks the user and
/// before every run of an agent, so a switch that another process turned off takes effect at the next call.
/// </para>
/// <para>
/// Several processes write the file (each tool, and two windows of one tool). A write is atomic and is built from the file as it is: when another process changed the file
/// since this one read it, the store reads it again and applies the change once more, so neither change is lost. Values of tools and properties this version does not know
/// are kept as they are. A damaged file is never overwritten, so a hand edit that broke it survives until the user fixes it.
/// </para>
/// <para>
/// <see cref="StartWatching"/> follows the writes of other processes: the store reads the file again and raises <see cref="Changed"/> when a value changed. The event is
/// raised on the thread of the write or of the watcher, so a handler that touches the UI marshals itself.
/// </para>
/// </remarks>
public sealed partial class SuiteAgentSettingsStore : IDisposable
{
    // The watcher is made again after an error, a few times close together: a share that keeps failing would otherwise make and log it in a loop.
    private const int MaxWatcherRestarts = 5;
    private const long WatcherRestartWindowMilliseconds = 5 * 60 * 1000;

    private static readonly JsonSerializerOptions s_serializerOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        TypeInfoResolver = new DefaultJsonTypeInfoResolver()
    };

    // The first step takes a file written before it carried a version; there is none, so it changes nothing. The count of steps is the current version.
    private static readonly IReadOnlyList<Action<JsonObject>> s_upgrades = [static _ => { }];

    private readonly JsonSettingsStore<SettingsDocument> _store;
    private readonly ILogger _logger;
    private readonly object _gate = new();

    private FrozenDictionary<string, AgentToolSettings> _tools = FrozenDictionary<string, AgentToolSettings>.Empty;
    private FileSystemWatcher? _watcher;
    private int _watcherRestarts;
    private long _lastWatcherRestart;
    private int _reloadPending;
    private bool _isDisposed;

    /// <summary>
    /// Initializes a new instance of the <see cref="SuiteAgentSettingsStore"/> class over a file that is not read until <see cref="Load"/>.
    /// </summary>
    /// <param name="filePath">The full path of the file; it need not exist.</param>
    /// <param name="logger">Receives the files that cannot be read or written, or <see langword="null"/> to log nowhere.</param>
    public SuiteAgentSettingsStore(string filePath, ILogger? logger = null)
    {
        _logger = logger ?? NullLogger.Instance;
        _store = new JsonSettingsStore<SettingsDocument>(
            filePath,
            (JsonTypeInfo<SettingsDocument>)s_serializerOptions.GetTypeInfo(typeof(SettingsDocument)),
            createDefaults: static () => new SettingsDocument(),
            normalize: static document => document.Normalize(),
            options: new JsonSettingsStoreOptions { Upgrades = s_upgrades });

        _store.Changed += (_, _) => Refresh();
    }

    /// <summary>
    /// Raised after a value of any tool changed: a write of this store, or a read of the file that another process changed. Raised on the thread of the write or of the
    /// watcher.
    /// </summary>
    public event EventHandler? Changed;

    /// <summary>Gets the full path of the file.</summary>
    public string FilePath => _store.FilePath;

    /// <summary>Gets why the file is ignored and never written (it is damaged or of a newer version), or <see langword="null"/> when it was read or is missing.</summary>
    public string? RejectionReason => _store.RejectionReason;

    /// <summary>
    /// Reads the file for the first time. A file that cannot be read leaves every tool off.
    /// </summary>
    public void Load()
    {
        JsonSettingsLoadResult<SettingsDocument> load = _store.Load();

        LogRejection(load);
        Refresh();
    }

    /// <summary>
    /// Reads the file again, which picks up the writes of other processes and a hand edit, and raises <see cref="Changed"/> when a value changed. A file that cannot be read
    /// is logged and leaves every tool off.
    /// </summary>
    public void Reload()
    {
        try
        {
            // The store raises its own event after a reload, which refreshes the cache.
            JsonSettingsLoadResult<SettingsDocument> load = _store.Reload();

            LogRejection(load);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
        {
            LogRejected(_logger, FilePath, exception.Message, exception);
        }
    }

    /// <summary>
    /// Reads the file again when it can be read now, as <see cref="Reload"/> does. A file that is in use for a moment (another process is replacing it) changes nothing,
    /// instead of turning every tool off until the next read; the write that holds it raises another event of the watcher.
    /// </summary>
    public void ReloadIfReadable()
    {
        if (TryReadDocument(out _))
            Reload();
    }

    /// <summary>
    /// Gets the settings of a tool as this process read or wrote them last.
    /// </summary>
    /// <param name="toolId">The id of the tool.</param>
    /// <returns>The settings, or <see cref="AgentToolSettings.Off"/> when the file does not name the tool.</returns>
    public AgentToolSettings Get(string toolId)
    {
        lock (_gate)
            return _tools.GetValueOrDefault(toolId) ?? AgentToolSettings.Off;
    }

    /// <summary>
    /// Tells whether the file named the tool when this process read or wrote it last, which is how the settings of an earlier version are moved in once.
    /// </summary>
    /// <param name="toolId">The id of the tool.</param>
    /// <returns><see langword="true"/> when the file has an entry of the tool.</returns>
    public bool Contains(string toolId)
    {
        lock (_gate)
            return _tools.ContainsKey(toolId);
    }

    /// <summary>
    /// Reads the settings of a tool from the file as it is on the disk now: fresh, with no cache and nothing of this process.
    /// </summary>
    /// <param name="toolId">The id of the tool.</param>
    /// <returns>
    /// The settings; <see cref="AgentToolSettings.Off"/> when the file is missing or does not name the tool; <see langword="null"/> when the file is in use, damaged or of a
    /// newer version.
    /// </returns>
    /// <remarks>It reads the file, so it is not for a hot path.</remarks>
    public AgentToolSettings? ReadFresh(string toolId)
    {
        if (!TryReadDocument(out SettingsDocument? document))
            return null;

        return document?.Tools.GetValueOrDefault(toolId)?.ToSettings() ?? AgentToolSettings.Off;
    }

    /// <summary>
    /// Reads the master switch of a tool from the file as it is on the disk now.
    /// </summary>
    /// <param name="toolId">The id of the tool.</param>
    /// <returns>What the file says; anything that is not a clear answer is <see cref="AgentSwitchState.Unreadable"/>, which is never on.</returns>
    public AgentSwitchState ReadSwitch(string toolId)
        => ReadFresh(toolId) switch
        {
            null => AgentSwitchState.Unreadable,
            { Enabled: true } => AgentSwitchState.On,
            _ => AgentSwitchState.Off
        };

    /// <summary>
    /// Changes the settings of a tool and writes the file.
    /// </summary>
    /// <param name="toolId">The id of the tool.</param>
    /// <param name="change">Makes the new settings from the ones in the file; it may run more than once, so it makes them from its argument alone.</param>
    /// <returns>How the write ended. Nothing changes in this process when it did not save.</returns>
    public AgentSettingsWriteResult Update(string toolId, Func<AgentToolSettings, AgentToolSettings> change)
        => Write(toolId, change, onlyWhenMissing: false);

    /// <summary>
    /// Moves the agent settings of an earlier version of a tool into the file once: when the file has no entry of the tool, the earlier settings are written as its entry.
    /// </summary>
    /// <param name="toolId">The id of the tool.</param>
    /// <param name="readEarlier">
    /// Reads the settings that the tool kept itself before the suite file existed, or returns <see langword="null"/> when it kept none. It runs only when the file has no
    /// entry of the tool.
    /// </param>
    /// <returns>How the write ended; a tool that has an entry, or whose earlier settings are all off, writes nothing and is saved.</returns>
    /// <remarks>
    /// Earlier settings that are all off are not written, so the file is made only when something is on; the earlier settings are read again at the next start, which
    /// finds them off again or gone.
    /// </remarks>
    public AgentSettingsWriteResult MoveInEarlierSettings(string toolId, Func<AgentToolSettings?> readEarlier)
    {
        if (Contains(toolId))
            return AgentSettingsWriteResult.Saved;

        AgentToolSettings? earlier = readEarlier();

        if (earlier is null || earlier.HasSameValues(AgentToolSettings.Off))
            return AgentSettingsWriteResult.Saved;

        AgentSettingsWriteResult result = Write(toolId, _ => earlier, onlyWhenMissing: true);

        if (result.IsSaved)
            LogMovedIn(_logger, toolId, FilePath);

        return result;
    }

    /// <summary>
    /// Starts to follow the writes of other processes: the store reads the file again after each one, and raises <see cref="Changed"/> when a value changed. The shared folder of
    /// the suite is created when it does not exist.
    /// </summary>
    public void StartWatching()
    {
        lock (_gate)
        {
            if (_isDisposed || _watcher is not null)
                return;
        }

        CreateWatcher();
    }

    /// <inheritdoc />
    public void Dispose()
    {
        FileSystemWatcher? watcher;

        lock (_gate)
        {
            _isDisposed = true;
            watcher = _watcher;
            _watcher = null;
        }

        watcher?.Dispose();
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "The agent settings file {File} is ignored until it is fixed: {Reason}")]
    private static partial void LogRejected(ILogger logger, string file, string? reason, Exception? exception);

    [LoggerMessage(Level = LogLevel.Warning, Message = "The agent settings file {File} was not written: {Reason}")]
    private static partial void LogWriteFailed(ILogger logger, string file, string? reason, Exception? exception);

    [LoggerMessage(Level = LogLevel.Debug, Message = "The agent settings file {File} could not be read fresh; the agents of every tool count as off for this call.")]
    private static partial void LogFreshReadFailed(ILogger logger, string file, Exception exception);

    [LoggerMessage(Level = LogLevel.Information, Message = "The agent settings of {Tool} were moved into {File}.")]
    private static partial void LogMovedIn(ILogger logger, string tool, string file);

    [LoggerMessage(Level = LogLevel.Warning, Message = "The agent settings file {File} cannot be watched; the switches are read at the next call of an agent.")]
    private static partial void LogWatchFailed(ILogger logger, string file, Exception? exception);

    // Reads the file fresh from the disk. A missing file is read, with no document; anything that is not a clear document (in use, damaged, a newer version) is not read.
    private bool TryReadDocument(out SettingsDocument? document)
    {
        document = null;

        try
        {
            using var stream = new FileStream(FilePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            var options = new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };

            if (JsonNode.Parse(stream, documentOptions: options) is not JsonObject root)
                return false;

            if (root.TryGetPropertyValue("version", out JsonNode? version) && (version is null || version.GetValue<int>() > s_upgrades.Count))
                return false;

            document = root.Deserialize((JsonTypeInfo<SettingsDocument>)s_serializerOptions.GetTypeInfo(typeof(SettingsDocument)))?.Normalize();

            return document is not null;
        }
        catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException)
        {
            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException or InvalidOperationException or FormatException)
        {
            LogFreshReadFailed(_logger, FilePath, exception);

            return false;
        }
    }

    private AgentSettingsWriteResult Write(string toolId, Func<AgentToolSettings, AgentToolSettings> change, bool onlyWhenMissing)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(toolId);

        if (_store.RejectionReason is { } rejected)
            return new AgentSettingsWriteResult(false, rejected);

        try
        {
            // The store builds the document from the current one inside its gate. A conflict means another process changed the file and the store has read it again; the
            // change is applied to that document once more.
            JsonSettingsSaveResult save = _store.Update(document => Apply(document, toolId, change, onlyWhenMissing));

            if (save.Outcome is JsonSettingsSaveOutcome.Conflict)
                save = _store.Update(document => Apply(document, toolId, change, onlyWhenMissing));

            if (save.Outcome is JsonSettingsSaveOutcome.Saved or JsonSettingsSaveOutcome.Merged)
            {
                Refresh();

                return AgentSettingsWriteResult.Saved;
            }

            string reason = save.RejectionReason ?? save.Exception?.Message ?? save.Outcome.ToString();

            LogWriteFailed(_logger, FilePath, reason, save.Exception);

            return new AgentSettingsWriteResult(false, reason);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
        {
            LogWriteFailed(_logger, FilePath, exception.Message, exception);

            return new AgentSettingsWriteResult(false, exception.Message);
        }
    }

    // Runs inside the gate of the store, so it changes only the copy it is given.
    private static SettingsDocument Apply(SettingsDocument document, string toolId, Func<AgentToolSettings, AgentToolSettings> change, bool onlyWhenMissing)
    {
        document.Normalize();

        bool exists = document.Tools.TryGetValue(toolId, out ToolDocument? tool);

        if (onlyWhenMissing && exists)
            return document;

        tool ??= new ToolDocument();
        tool.SetFrom(change(tool.ToSettings()));
        document.Tools[toolId] = tool;

        return document;
    }

    // Rebuilds the cache from the document of the store, and raises the event only when a value changed: the watcher sees the writes of this process too.
    private void Refresh()
    {
        SettingsDocument document = _store.Current;
        FrozenDictionary<string, AgentToolSettings> tools = (document.Tools ?? []).ToFrozenDictionary(
            static pair => pair.Key,
            static pair => (pair.Value ?? new ToolDocument()).ToSettings(),
            StringComparer.Ordinal);

        bool changed;

        lock (_gate)
        {
            changed = !HaveSameValues(_tools, tools);
            _tools = tools;
        }

        if (changed)
            Changed?.Invoke(this, EventArgs.Empty);
    }

    private static bool HaveSameValues(FrozenDictionary<string, AgentToolSettings> left, FrozenDictionary<string, AgentToolSettings> right)
        => left.Count == right.Count && left.All(pair => right.TryGetValue(pair.Key, out AgentToolSettings? other) && pair.Value.HasSameValues(other));

    private void LogRejection(JsonSettingsLoadResult<SettingsDocument> load)
    {
        if (load.Outcome is JsonSettingsLoadOutcome.Rejected or JsonSettingsLoadOutcome.Failed)
            LogRejected(_logger, FilePath, load.RejectionReason, load.Exception);
    }

    private void CreateWatcher()
    {
        string? folder = Path.GetDirectoryName(FilePath);

        if (string.IsNullOrEmpty(folder))
            return;

        try
        {
            _ = Directory.CreateDirectory(folder);

            var watcher = new FileSystemWatcher(folder, Path.GetFileName(FilePath))
            {
                NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.Size | NotifyFilters.FileName
            };

            watcher.Changed += HandleFileChanged;
            watcher.Created += HandleFileChanged;
            watcher.Renamed += HandleFileChanged;
            watcher.Deleted += HandleFileChanged;
            watcher.Error += HandleWatcherError;

            lock (_gate)
            {
                if (_isDisposed)
                {
                    watcher.Dispose();

                    return;
                }

                _watcher?.Dispose();
                _watcher = watcher;
            }

            watcher.EnableRaisingEvents = true;
        }
        catch (Exception exception) when (exception is IOException or ArgumentException or UnauthorizedAccessException)
        {
            LogWatchFailed(_logger, FilePath, exception);
        }
    }

    // One read answers the events that come together (an atomic write makes several), on a pool thread, so the watcher thread never waits for the file.
    private void HandleFileChanged(object sender, FileSystemEventArgs e)
    {
        _ = Interlocked.Exchange(ref _watcherRestarts, 0);

        if (Interlocked.Exchange(ref _reloadPending, 1) == 0)
            _ = Task.Run(ReloadFromWatcher);
    }

    private void ReloadFromWatcher()
    {
        _ = Interlocked.Exchange(ref _reloadPending, 0);

        lock (_gate)
        {
            if (_isDisposed)
                return;
        }

        ReloadIfReadable();
    }

    // A buffer overflow or a removed folder ends the watching silently: it is logged, the watcher is made again, and the file is read once, because the events in between are lost.
    private void HandleWatcherError(object sender, ErrorEventArgs e)
    {
        LogWatchFailed(_logger, FilePath, e.GetException());

        long now = Environment.TickCount64;

        if (now - Interlocked.Read(ref _lastWatcherRestart) > WatcherRestartWindowMilliseconds)
            _ = Interlocked.Exchange(ref _watcherRestarts, 0);

        _ = Interlocked.Exchange(ref _lastWatcherRestart, now);

        if (Interlocked.Increment(ref _watcherRestarts) > MaxWatcherRestarts)
        {
            lock (_gate)
            {
                _watcher?.Dispose();
                _watcher = null;
            }

            return;
        }

        CreateWatcher();
        HandleFileChanged(sender, new FileSystemEventArgs(WatcherChangeTypes.Changed, Path.GetDirectoryName(FilePath) ?? string.Empty, Path.GetFileName(FilePath)));
    }

    /// <summary>
    /// The document of the file: the settings of each tool by id, and whatever else a newer version wrote.
    /// </summary>
    internal sealed class SettingsDocument
    {
        public Dictionary<string, ToolDocument> Tools { get; set; } = new(StringComparer.Ordinal);

        [JsonExtensionData]
        public Dictionary<string, JsonElement>? Extra { get; set; }

        // A hand edit may write null for a tool or for the list; it counts as nothing set.
        public SettingsDocument Normalize()
        {
            Dictionary<string, ToolDocument> tools = new(StringComparer.Ordinal);

            foreach ((string id, ToolDocument? tool) in Tools ?? [])
            {
                if (!string.IsNullOrWhiteSpace(id))
                    tools[id] = (tool ?? new ToolDocument()).Normalize();
            }

            Tools = tools;

            return this;
        }
    }

    /// <summary>
    /// The settings of one tool in the file.
    /// </summary>
    internal sealed class ToolDocument
    {
        public bool Enabled { get; set; }

        public bool AutoMode { get; set; }

        public Dictionary<string, bool> Commands { get; set; } = new(StringComparer.Ordinal);

        [JsonExtensionData]
        public Dictionary<string, JsonElement>? Extra { get; set; }

        public ToolDocument Normalize()
        {
            Commands = new Dictionary<string, bool>(Commands ?? [], StringComparer.Ordinal);

            return this;
        }

        public AgentToolSettings ToSettings()
            => new()
            {
                Enabled = Enabled,
                AutoMode = AutoMode,
                CommandChoices = (Commands ?? []).ToFrozenDictionary(StringComparer.Ordinal)
            };

        public void SetFrom(AgentToolSettings settings)
        {
            Enabled = settings.Enabled;
            AutoMode = settings.AutoMode;
            Commands = new Dictionary<string, bool>(settings.CommandChoices, StringComparer.Ordinal);
        }
    }
}
