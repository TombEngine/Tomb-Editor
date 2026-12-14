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

namespace WadTool.Settings;

/// <summary>
/// Keeps <see cref="WadToolSettings"/> in a JSON file over <see cref="JsonSettingsStore{T}"/> of the Toolkit (the parse, the defaults and the atomic write).
/// </summary>
/// <remarks>
/// <para>
/// The store holds the settings of the session itself, and the Toolkit store is only the file: a change is always in <see cref="Current"/>, and a write that fails
/// (the file is locked, another instance changed it and the merge failed, the disk is full) is logged and tried again with the next change, which writes the whole document, or with
/// <see cref="Flush"/>, which the program calls when the window closes.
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
public sealed class WadToolSettingsStore : IWadToolSettingsStore
{
    private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

    private static readonly JsonSerializerOptions s_options = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        TypeInfoResolver = new DefaultJsonTypeInfoResolver()
    };

    private static readonly HashSet<string> s_logLevels = new(["Trace", "Debug", "Info", "Warn", "Error", "Fatal", "Off"], StringComparer.OrdinalIgnoreCase);

    // The lowest depth of the undo of the animation editor that makes sense; the dialog of the options allows no less.
    private const int MinUndoDepth = 1;

    // A font needs a size of at least 1 to be drawn, and the dialog of the options allows a field of view from 10 to 179 degrees; a value outside is not a setting of the user but a damaged file.
    private const int MinFontSize = 1;
    private const float MinFieldOfView = 10.0f;
    private const float MaxFieldOfView = 179.0f;

    private static readonly WadToolSettings s_defaults = new();

    private readonly object _gate = new();
    private readonly JsonSettingsStore<WadToolSettings> _store;
    private ICollection<LogEventInfo>? _startupLog;

    private WadToolSettings _current = new();
    private readonly List<Func<WadToolSettings, WadToolSettings>> _unwritten = [];

    private bool _isReadOnly;

    /// <summary>
    /// Initializes a new instance of the <see cref="WadToolSettingsStore"/> class over a file that is not read until <see cref="Open"/>.
    /// </summary>
    /// <param name="filePath">The path of the settings file.</param>
    /// <param name="startupLog">
    /// Receives the warnings of the start, which happen before the log is configured, or <see langword="null"/> to log them at once. The program gives them to
    /// <c>Logging</c>, which writes them when it starts.
    /// </param>
    public WadToolSettingsStore(string filePath, ICollection<LogEventInfo>? startupLog = null)
    {
        _startupLog = startupLog;
        _store = new JsonSettingsStore<WadToolSettings>(
            filePath,
            (JsonTypeInfo<WadToolSettings>)s_options.GetTypeInfo(typeof(WadToolSettings)),
            static () => new WadToolSettings(),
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
    /// <remarks>Version 1 is the first shape, so its step changes nothing. A later change of the shape appends a step.</remarks>
    public static IReadOnlyList<Action<JsonObject>> Upgrades { get; } = [static _ => { }];

    /// <inheritdoc />
    public event EventHandler? Changed;

    /// <inheritdoc />
    public WadToolSettings Current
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
    public static WadToolSettingsStore Open(string filePath, Func<WadToolSettings> readLegacy, ICollection<LogEventInfo>? startupLog = null)
    {
        var store = new WadToolSettingsStore(filePath, startupLog);

        if (store.FileIsOfANewerVersion())
        {
            store.Warn(null, "The settings file {0} was written by a newer version of WadTool. It is left as it is, the defaults apply and nothing is saved in this session.", filePath);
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
    public void Update(Func<WadToolSettings, WadToolSettings> change)
    {
        lock (_gate)
            Commit(change);

        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <inheritdoc />
    public WadToolSettings? ReadPersisted()
    {
        lock (_gate)
        {
            if (_isReadOnly)
                return null;
        }

        // A missing file is "cannot tell" too: another window that saves publishes the file with a replace, which may leave no file for a moment (DECISIONS-SUITE G.26).
        if (ReadFile(out JsonObject? root) is not FileState.Read || root is null)
            return null;

        try
        {
            if (root.Deserialize((JsonTypeInfo<WadToolSettings>)s_options.GetTypeInfo(typeof(WadToolSettings))) is not { } settings)
                return null;

            settings = Normalize(settings);

            // What the next write would make: the file, with the changes of this window that it does not hold yet. Only a change of this window to the same value outranks the file.
            Func<WadToolSettings, WadToolSettings>[] pending;

            lock (_gate)
                pending = [.. _unwritten];

            return pending.Aggregate(settings, static (current, change) => Normalize(change(current)));
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <inheritdoc />
    public bool HasUnwrittenChanges
    {
        get
        {
            lock (_gate)
                return _unwritten.Count > 0;
        }
    }

    /// <inheritdoc />
    public void Flush()
    {
        bool written = false;

        lock (_gate)
        {
            if (!_isReadOnly && _unwritten.Count > 0)
            {
                Write();
                written = _unwritten.Count == 0;
            }
        }

        // The write of a retry may have merged what another window wrote into the document of the session: whoever follows the settings has to hear of it, as after Update.
        if (written)
            Changed?.Invoke(this, EventArgs.Empty);
    }

    private static WadToolSettings Normalize(WadToolSettings settings)
        => settings with
        {
            LogMinLevel = s_logLevels.TryGetValue(settings.LogMinLevel ?? string.Empty, out string? level) ? level : s_defaults.LogMinLevel,
            LogArchiveCount = Math.Max(0, settings.LogArchiveCount),
            ReferenceProject = settings.ReferenceProject ?? string.Empty,
            AnimationEditorUndoDepth = Math.Max(MinUndoDepth, settings.AnimationEditorUndoDepth),
            AnimationEditorDockLayout = settings.AnimationEditorDockLayout ?? string.Empty,
            AnimationEditorDockLayoutVersion = Math.Max(0, settings.AnimationEditorDockLayoutVersion),
            AnimationEditorSoundPreviewType = NormalizeSoundPreviewType(settings.AnimationEditorSoundPreviewType),
            Rendering3DFontName = string.IsNullOrWhiteSpace(settings.Rendering3DFontName) ? s_defaults.Rendering3DFontName : settings.Rendering3DFontName,
            Rendering3DFontSize = Math.Max(MinFontSize, settings.Rendering3DFontSize),
            RenderingItemNavigationSpeedMouseWheelZoom = NormalizeSpeed(settings.RenderingItemNavigationSpeedMouseWheelZoom, s_defaults.RenderingItemNavigationSpeedMouseWheelZoom),
            RenderingItemNavigationSpeedMouseZoom = NormalizeSpeed(settings.RenderingItemNavigationSpeedMouseZoom, s_defaults.RenderingItemNavigationSpeedMouseZoom),
            RenderingItemNavigationSpeedMouseTranslate = NormalizeSpeed(settings.RenderingItemNavigationSpeedMouseTranslate, s_defaults.RenderingItemNavigationSpeedMouseTranslate),
            RenderingItemNavigationSpeedMouseRotate = NormalizeSpeed(settings.RenderingItemNavigationSpeedMouseRotate, s_defaults.RenderingItemNavigationSpeedMouseRotate),
            RenderingItemFieldOfView = float.IsFinite(settings.RenderingItemFieldOfView)
                ? Math.Clamp(settings.RenderingItemFieldOfView, MinFieldOfView, MaxFieldOfView)
                : s_defaults.RenderingItemFieldOfView,
            RenderingItemBackgroundColor = settings.RenderingItemBackgroundColor ?? s_defaults.RenderingItemBackgroundColor,
            Windows = NormalizeWindows(settings.Windows),

            // The list stays as it is: the merge writes the raw list and removes only what the document of the session held, so folding or capping it here would leave the
            // dropped entries in the file for good. RecentFileList.Open folds and caps before the save, and RecentFileList.NewestFirst shows at most the cap.
            RecentFiles = settings.RecentFiles ?? []
        };

    // A speed is not negative; a value that is not a number is the default.
    private static float NormalizeSpeed(float speed, float fallback)
        => float.IsFinite(speed) ? Math.Max(0.0f, speed) : fallback;

    // An unknown name of a surface (a typing error in the file) is the default, and a known one gets the spelling of the enum.
    private static string NormalizeSoundPreviewType(string? name)
        => Enum.TryParse(name, ignoreCase: true, out SoundPreviewType type) && Enum.IsDefined(type) ? type.ToString() : WadToolSettings.DefaultSoundPreviewType;

    // Every window has an entry: a missing one is the default of its key, an entry without a size gets the default size, and a place needs both of its coordinates.
    private static Dictionary<string, WadToolWindowPlacement> NormalizeWindows(IReadOnlyDictionary<string, WadToolWindowPlacement>? windows)
    {
        var result = new Dictionary<string, WadToolWindowPlacement>(StringComparer.Ordinal);

        foreach (var (key, placement) in windows ?? WadToolWindowPlacement.Defaults)
        {
            if (placement is null)
                continue;

            bool hasPosition = placement.Left is not null && placement.Top is not null;
            var fallback = WadToolWindowPlacement.Defaults.GetValueOrDefault(key);

            result[key] = placement with
            {
                Left = hasPosition ? placement.Left : null,
                Top = hasPosition ? placement.Top : null,
                Width = placement.Width > 0 ? placement.Width : fallback?.Width ?? placement.Width,
                Height = placement.Height > 0 ? placement.Height : fallback?.Height ?? placement.Height
            };
        }

        foreach (var (key, placement) in WadToolWindowPlacement.Defaults)
            result.TryAdd(key, placement);

        return result;
    }

    // The file is of a newer version when its "version" is more than the steps of this build. The Toolkit store reads such a file under the merge policy, which this program does not want.
    // A file that cannot be parsed is not told: the load that follows decides whether it is damaged.
    private bool FileIsOfANewerVersion()
        => ReadFile(out _, applyUpgrades: false) is FileState.Newer;

    private enum FileState
    {
        Missing,
        Unreadable,
        Newer,
        Read
    }

    // The one parse of the file for the checks that look at it from outside the Toolkit store: the version is read, and the steps of Upgrades that the file has not been through are applied to
    // the tree, so a later step that moves a property is seen by every reader.
    private FileState ReadFile(out JsonObject? root, bool applyUpgrades = true)
    {
        root = null;

        try
        {
            if (!File.Exists(FilePath))
                return FileState.Missing;

            ReadOnlySpan<byte> bytes = File.ReadAllBytes(FilePath);

            if (JsonNode.Parse(bytes.StartsWith(Encoding.UTF8.Preamble) ? bytes[Encoding.UTF8.Preamble.Length..] : bytes) is not JsonObject parsed)
                return FileState.Unreadable;

            long version = parsed["version"] is JsonValue value && value.TryGetValue(out long number) ? number : 0;

            if (version > Upgrades.Count)
                return FileState.Newer;

            if (applyUpgrades)
            {
                for (int step = (int)Math.Max(0, version); step < Upgrades.Count; step++)
                    Upgrades[step](parsed);
            }

            root = parsed;

            return FileState.Read;
        }
        catch (Exception exception) when (!IsCritical(exception))
        {
            // A file that cannot be read, parsed or upgraded now is "cannot tell", never an exception at the start or in a check of the bridge.
            return FileState.Unreadable;
        }
    }

    // The change is in the document of the session first, whatever happens to the write, and stays on the list of the changes that no write has taken yet. A save that finds the
    // file changed by another instance merges with it, and the document of the session then takes what the merge made, which holds our values and the values the other
    // instance changed. A conflict that the merge could not settle has reloaded the file; the unwritten changes are applied to what the file holds now and saved.
    private void Commit(Func<WadToolSettings, WadToolSettings> change)
    {
        _current = Normalize(change(_current));

        // A session that never writes has nothing to remember for a retry.
        if (_isReadOnly)
            return;

        _unwritten.Add(change);
        Write();
    }

    // Writes the document of the session. A failure leaves the changes on the list, and the next write or Flush tries again.
    private void Write()
    {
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
    private void WriteMigrated(Func<WadToolSettings> readLegacy)
    {
        WadToolSettings migrated;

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
