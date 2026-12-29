#nullable enable

using NLog;
using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using TombLib.Utils;
using TombLib.Workbench.Settings;

namespace SoundTool.Settings;

/// <summary>
/// Keeps <see cref="SoundToolSettings"/> in a JSON file: the shape of the file of SoundTool for the shared <see cref="JsonRecordStore{T}"/>, which reads, merges and writes it.
/// </summary>
public sealed class SoundToolSettingsStore : JsonRecordStore<SoundToolSettings>, ISoundToolSettingsStore
{
    private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

    private static readonly HashSet<string> s_logLevels = new(["Trace", "Debug", "Info", "Warn", "Error", "Fatal", "Off"], StringComparer.OrdinalIgnoreCase);

    private readonly StartupLog _log;

    /// <summary>
    /// Initializes a new instance of the <see cref="SoundToolSettingsStore"/> class over a file that is not read until <see cref="Open"/>.
    /// </summary>
    /// <param name="filePath">The path of the settings file.</param>
    /// <param name="startupLog">
    /// Receives the warnings of the start, which happen before the log is configured, or <see langword="null"/> to log them at once. The program gives them to
    /// <c>Logging</c>, which writes them when it starts.
    /// </param>
    public SoundToolSettingsStore(string filePath, ICollection<LogEventInfo>? startupLog = null)
        : this(filePath, new StartupLog(s_logger, startupLog))
    { }

    private SoundToolSettingsStore(string filePath, StartupLog log)
        : base(filePath, CreateFormat(), log.Warn)
        => _log = log;

    /// <summary>
    /// Gets the steps that bring an older file up to the current shape. The version of the file is the number of steps; the first step takes a file
    /// that was written before it carried a version.
    /// </summary>
    /// <remarks>
    /// Version 1 is the first shape, so its step changes nothing. Version 2 keeps each recent file with the time of its opening (see <see cref="RecentFileList"/>): the step turns the
    /// list of paths of version 1, which was meant to be the newest first, into entries whose times fall along that order. A later change of the shape appends a step.
    /// </remarks>
    public static IReadOnlyList<Action<JsonObject>> Upgrades { get; } = [static _ => { }, ConvertRecentFilesToEntries];

    /// <summary>Stops collecting the warnings of the start, once the log is configured and the collection was handed to it; later warnings are logged at once.</summary>
    public void EndStartupLog()
        => _log.End();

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
        store.Load(readLegacy);

        return store;
    }

    private static JsonRecordFormat<SoundToolSettings> CreateFormat() => new()
    {
        ProgramName = "SoundTool",
        CreateDefaults = static () => new SoundToolSettings(),
        Normalize = Normalize,
        Upgrades = Upgrades,

        // Two instances add recent files or turn on extensions at the same time: a merge keeps what each added, and not only the list of the one that saved last.
        SetValuedProperties = ["recentFiles", "extensionsTurnedOn"],
        SetAside = static path => UnreadableFile.SetAside(path)
    };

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
            ExtensionsTurnedOn = settings.ExtensionsTurnedOn ?? [],
            ExtensionsHiddenInStatusBar = settings.ExtensionsHiddenInStatusBar ?? [],
            ExtensionOptions = settings.ExtensionOptions ?? FrozenDictionary<string, string>.Empty,
            ExtensionWindows = settings.ExtensionWindows ?? FrozenDictionary<string, string>.Empty,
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
}
