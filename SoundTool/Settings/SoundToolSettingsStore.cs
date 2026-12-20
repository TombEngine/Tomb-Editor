#nullable enable

using Nickelony.Toolkit.Settings;
using NLog;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization.Metadata;
using System.Threading;
using TombLib.Utils;

namespace SoundTool.Settings;

/// <summary>
/// Keeps <see cref="SoundToolSettings"/> in a JSON file over <see cref="JsonSettingsStore{T}"/> of the Toolkit (the parse, the defaults and the atomic write).
/// </summary>
/// <remarks>
/// <para>
/// The store holds the settings of the session itself, and the Toolkit store is only the file: a change is always in <see cref="Current"/>, and a write that fails
/// (the file is locked, another instance changed it and the merge failed, the disk is full) is logged and tried again with the next change, which writes the whole document.
/// </para>
/// <para>
/// A file that is not valid settings JSON is moved aside under a name of its own (<c>.corrupt-</c> and the time, never over an older backup) and the defaults apply. A file
/// of a newer version is not touched: the defaults apply for the session, the file is never written, and the changes of the session live in memory only.
/// A file that cannot be read now (in use, access denied) is left as it is and treated the same way.
/// </para>
/// <para>
/// When the file does not exist, <see cref="Open"/> asks for the settings of the earlier versions once and writes them as the first file; if the write fails the session still uses them.
/// </para>
/// </remarks>
public sealed class SoundToolSettingsStore : ISoundToolSettingsStore
{
    private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

    private static readonly JsonSerializerOptions s_options = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        TypeInfoResolver = new DefaultJsonTypeInfoResolver()
    };

    private static readonly HashSet<string> s_logLevels = new(["Trace", "Debug", "Info", "Warn", "Error", "Fatal", "Off"], StringComparer.OrdinalIgnoreCase);

    // The name under which the files of earlier versions kept the switch of the agent bridge, which now lives in the agent settings of the suite.
    private const string EarlierAgentSwitchProperty = "agentBridgeEnabled";

    private readonly object _gate = new();
    private readonly JsonSettingsStore<SoundToolSettings> _store;
    private ICollection<LogEventInfo>? _startupLog;

    private SoundToolSettings _current = new();
    private readonly List<Func<SoundToolSettings, SoundToolSettings>> _unwritten = [];

    private bool _isReadOnly;

    /// <summary>
    /// Initializes a new instance of the <see cref="SoundToolSettingsStore"/> class over a file that is not read until <see cref="Open"/>.
    /// </summary>
    /// <param name="filePath">The path of the settings file.</param>
    /// <param name="startupLog">
    /// Receives the warnings of the start, which happen before the log is configured, or <see langword="null"/> to log them at once. The program gives them to
    /// <c>Logging</c>, which writes them when it starts.
    /// </param>
    public SoundToolSettingsStore(string filePath, ICollection<LogEventInfo>? startupLog = null)
    {
        _startupLog = startupLog;
        _store = new JsonSettingsStore<SoundToolSettings>(
            filePath,
            (JsonTypeInfo<SoundToolSettings>)s_options.GetTypeInfo(typeof(SoundToolSettings)),
            static () => new SoundToolSettings(),
            Normalize,
            new JsonSettingsStoreOptions
            {
                Upgrades = Upgrades,
                ConflictPolicy = JsonSettingsConflictPolicy.Merge,

                // Two instances add recent files at the same time: a merge keeps the files that each added, and not only the list of the one that saved last.
                SetValuedProperties = ["recentFiles"]
            });
    }

    /// <summary>
    /// Gets the steps that bring an older file up to the current shape. The version of the file is the number of steps; the first step takes a file
    /// that was written before it carried a version.
    /// </summary>
    /// <remarks>
    /// Version 1 is the first shape, so its step changes nothing. Version 2 keeps each recent file with the time of its opening (see <see cref="RecentFileList"/>): the step turns the
    /// list of paths of version 1, which was meant to be the newest first, into entries whose times fall along that order. A later change of the shape appends a step.
    /// </remarks>
    public static IReadOnlyList<Action<JsonObject>> Upgrades { get; } = [static _ => { }, ConvertRecentFilesToEntries];

    /// <inheritdoc />
    public event EventHandler? Changed;

    /// <inheritdoc />
    public SoundToolSettings Current
    {
        get
        {
            lock (_gate)
                return _current;
        }
    }

    /// <summary>Gets the path of the settings file.</summary>
    public string FilePath => _store.FilePath;

    /// <summary>Stops collecting the warnings of the start, once the log is configured and the collection was handed to it; later warnings are logged at once.</summary>
    public void EndStartupLog()
    {
        lock (_gate)
            _startupLog = null;
    }

    // For the tests: a change is in the session and not in the file because the write of it failed.
    internal bool HasUnwrittenChanges
    {
        get
        {
            lock (_gate)
                return _unwritten.Count > 0;
        }
    }

    /// <summary>Gets a value indicating whether the file is never written in this session, because it is of a newer version or cannot be read.</summary>
    public bool IsReadOnly
    {
        get
        {
            lock (_gate)
                return _isReadOnly;
        }
    }

    /// <summary>
    /// Opens the settings file, and makes it from the earlier settings when it does not exist yet.
    /// </summary>
    /// <param name="filePath">The path of the settings file.</param>
    /// <param name="readLegacy">Reads the settings of the earlier versions; it runs only when the file is missing, and a failure of it gives the defaults.</param>
    /// <param name="startupLog">Receives the warnings of the start (see the constructor), or <see langword="null"/> to log them at once.</param>
    /// <returns>The store, loaded.</returns>
    public static SoundToolSettingsStore Open(string filePath, Func<SoundToolSettings> readLegacy, ICollection<LogEventInfo>? startupLog = null)
    {
        var store = new SoundToolSettingsStore(filePath, startupLog);

        if (store.FileIsOfANewerVersion())
        {
            store.Warn(null, "The settings file {0} was written by a newer version of SoundTool. It is left as it is, the defaults apply and nothing is saved in this session.", filePath);
            store._isReadOnly = true;

            return store;
        }

        var load = store._store.Load();

        switch (load.Outcome)
        {
            case JsonSettingsLoadOutcome.Read:
                store._current = store._store.Current;
                break;

            case JsonSettingsLoadOutcome.Missing:
                store.WriteMigrated(readLegacy);
                break;

            case JsonSettingsLoadOutcome.Rejected:
                store.Warn(load.Exception, "The settings file {0} is not valid ({1}); it is set aside and the defaults apply.", filePath, load.RejectionReason);
                store.SetAsideAndReload();
                break;

            default:
                store.Warn(load.Exception, "The settings file {0} cannot be read now ({1}); the defaults apply, and the file is left as it is and not saved in this session.", filePath, load.Outcome);
                store._isReadOnly = true;
                break;
        }

        return store;
    }

    /// <inheritdoc />
    /// <remarks>
    /// <paramref name="change"/> may run more than once (on the document of the session, and again on the file of another instance after a conflict), so it must make its
    /// new settings from its argument alone.
    /// </remarks>
    public void Update(Func<SoundToolSettings, SoundToolSettings> change)
    {
        lock (_gate)
            Commit(change);

        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <inheritdoc />
    /// <remarks>The value is read from the file as it is on the disk; the program reads it before anything writes the settings, which may drop it.</remarks>
    public bool ReadEarlierAgentSwitch()
    {
        try
        {
            if (!File.Exists(FilePath))
                return false;

            ReadOnlySpan<byte> bytes = File.ReadAllBytes(FilePath);

            return JsonNode.Parse(bytes.StartsWith(Encoding.UTF8.Preamble) ? bytes[Encoding.UTF8.Preamble.Length..] : bytes) is JsonObject root
                && root[EarlierAgentSwitchProperty] is JsonValue value
                && value.TryGetValue(out bool enabled)
                && enabled;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
        {
            return false;
        }
    }

    private static SoundToolSettings Normalize(SoundToolSettings settings)
        => settings with
        {
            ReferenceProject = settings.ReferenceProject ?? string.Empty,
            LastCatalogPath = settings.LastCatalogPath ?? string.Empty,
            LastMainSfxSamplePath = settings.LastMainSfxSamplePath ?? string.Empty,
            LastMainSfxPath = settings.LastMainSfxPath ?? string.Empty,
            LogMinLevel = s_logLevels.TryGetValue(settings.LogMinLevel ?? string.Empty, out string? level) ? level : "Debug",
            LogArchiveCount = Math.Max(0, settings.LogArchiveCount),

            // The list stays as it is: the merge writes the raw list and removes only what the document of the session held, so folding or capping it here would leave the
            // dropped entries in the file for good. RecentFileList.Open folds and caps before the save, and RecentFileList.NewestFirst shows at most the cap.
            RecentFiles = settings.RecentFiles ?? [],
            Window = settings.Window ?? new SoundToolWindowPlacement()
        };

    // The step from version 1 to 2: a path of the old list becomes an entry. The times are a function of the file alone (the last path gets one second after the epoch, each path
    // before it a second more), because the merge of the Toolkit runs the upgrade again on every read of a file that is still of version 1: a time from the clock would differ
    // between the load and the merge, and the merge would take the entries of the second read for entries of another instance. Every opening is later than the epoch.
    // An entry that is one already stays.
    private static void ConvertRecentFilesToEntries(JsonObject root)
    {
        if (root["recentFiles"] is not JsonArray files)
            return;

        var nodes = files.ToList();
        int count = nodes.Count(static node => node is JsonValue value && value.TryGetValue(out string? path) && !string.IsNullOrWhiteSpace(path));
        var entries = new JsonArray();
        int index = 0;

        foreach (var node in nodes)
        {
            if (node is JsonValue value && value.TryGetValue(out string? path))
            {
                if (!string.IsNullOrWhiteSpace(path))
                    entries.Add(new JsonObject { ["path"] = path, ["opened"] = DateTime.UnixEpoch.AddSeconds(count - index++) });
            }
            else if (node is JsonObject entry)
            {
                entries.Add(entry.DeepClone());
            }
        }

        root["recentFiles"] = entries;
    }

    // The file is of a newer version when its "version" is more than the steps of this build. The Toolkit store reads such a file under the merge policy, which this program does not want.
    // A file that cannot be parsed is not told: the load that follows decides whether it is damaged.
    private bool FileIsOfANewerVersion()
    {
        try
        {
            if (!File.Exists(FilePath))
                return false;

            ReadOnlySpan<byte> bytes = File.ReadAllBytes(FilePath);

            return JsonNode.Parse(bytes.StartsWith(Encoding.UTF8.Preamble) ? bytes[Encoding.UTF8.Preamble.Length..] : bytes) is JsonObject root
                && root["version"] is JsonValue version
                && version.TryGetValue(out long number)
                && number > Upgrades.Count;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
        {
            return false;
        }
    }

    // The change is in the document of the session first, whatever happens to the write, and stays on the list of the changes that no write has taken yet. A save that finds the
    // file changed by another instance merges with it, and the document of the session then takes what the merge made, which holds our values and the values the other
    // instance changed. A conflict that the merge could not settle has reloaded the file; the unwritten changes are applied to what the file holds now and saved.
    private void Commit(Func<SoundToolSettings, SoundToolSettings> change)
    {
        _current = Normalize(change(_current));

        // A session that never writes has nothing to remember for a retry.
        if (_isReadOnly)
            return;

        _unwritten.Add(change);

        try
        {
            var result = _store.Save(_current);

            if (result.Outcome is JsonSettingsSaveOutcome.Conflict)
                result = _store.Update(document => _unwritten.Aggregate(document, static (settings, pending) => pending(settings)));

            if (result.Outcome is JsonSettingsSaveOutcome.Saved or JsonSettingsSaveOutcome.Merged)
            {
                _current = _store.Current;
                _unwritten.Clear();
            }
            else
            {
                Warn(result.Exception, "The settings file {0} could not be written ({1}); the change stays in effect until the program ends.", FilePath, result.Outcome);
            }
        }
        catch (Exception exception) when (!IsCritical(exception))
        {
            Warn(exception, "The settings file {0} could not be written; the change stays in effect until the program ends.", FilePath);
        }
    }

    // The settings of the earlier versions are a convenience: a failure to read them gives the defaults for this session, and the file is not written, so the next start tries again.
    private void WriteMigrated(Func<SoundToolSettings> readLegacy)
    {
        SoundToolSettings migrated;

        try
        {
            migrated = readLegacy();
        }
        catch (Exception exception) when (!IsCritical(exception))
        {
            Warn(exception, "The settings of the earlier versions cannot be read; the defaults apply.");

            return;
        }

        lock (_gate)
            Commit(_ => migrated);
    }

    private void SetAsideAndReload()
    {
        string backup = FindFreeBackupName();

        try
        {
            File.Move(FilePath, backup, overwrite: false);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            Warn(exception, "The unreadable settings file {0} could not be set aside; it is left as it is and not saved in this session.", FilePath);
            _isReadOnly = true;

            return;
        }

        _ = _store.Load();
        _current = _store.Current;
    }

    // A backup never takes the name of an older one: the time makes the name, and a counter breaks a tie.
    private string FindFreeBackupName()
    {
        string stem = FilePath + ".corrupt-" + DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
        string name = stem;

        for (int counter = 2; File.Exists(name); counter++)
            name = stem + "-" + counter.ToString(CultureInfo.InvariantCulture);

        return name;
    }

    // The exceptions that no code recovers from; every other failure of a convenience, such as the migration, is logged and survived.
    internal static bool IsCritical(Exception exception)
        => exception is OutOfMemoryException or StackOverflowException or AccessViolationException or ThreadAbortException;

    // Before the log is configured the warnings are kept for the program to hand to Logging; afterwards they are logged at once.
    private void Warn(Exception? exception, string message, params object?[] arguments)
    {
        ICollection<LogEventInfo>? startupLog;

        lock (_gate)
            startupLog = _startupLog;

        if (startupLog is null)
            s_logger.Warn(exception, message, arguments);
        else
            startupLog.Add(new LogEventInfo(LogLevel.Warn, s_logger.Name, null, message, arguments, exception));
    }
}
