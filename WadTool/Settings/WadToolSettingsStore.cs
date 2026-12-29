#nullable enable

using NLog;
using System;
using System.Collections.Generic;
using System.Text.Json.Nodes;
using TombLib.Utils;
using TombLib.Workbench.Settings;

namespace WadTool.Settings;

/// <summary>
/// Keeps <see cref="WadToolSettings"/> in a JSON file: the shape of the file of WadTool for the shared <see cref="JsonRecordStore{T}"/>, which reads, merges and writes it.
/// </summary>
public sealed class WadToolSettingsStore : JsonRecordStore<WadToolSettings>, IWadToolSettingsStore
{
    private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

    private static readonly HashSet<string> s_logLevels = new(["Trace", "Debug", "Info", "Warn", "Error", "Fatal", "Off"], StringComparer.OrdinalIgnoreCase);

    // The lowest depth of the undo of the animation editor that makes sense; the dialog of the options allows no less.
    private const int MinUndoDepth = 1;

    // A font needs a size of at least 1 to be drawn, and the dialog of the options allows a field of view from 10 to 179 degrees; a value outside is not a setting of the user but a damaged file.
    private const int MinFontSize = 1;
    private const float MinFieldOfView = 10.0f;
    private const float MaxFieldOfView = 179.0f;

    private static readonly WadToolSettings s_defaults = new();

    private readonly StartupLog _log;

    /// <summary>
    /// Initializes a new instance of the <see cref="WadToolSettingsStore"/> class over a file that is not read until <see cref="Open"/>.
    /// </summary>
    /// <param name="filePath">The path of the settings file.</param>
    /// <param name="startupLog">
    /// Receives the warnings of the start, which happen before the log is configured, or <see langword="null"/> to log them at once. The program gives them to
    /// <c>Logging</c>, which writes them when it starts.
    /// </param>
    public WadToolSettingsStore(string filePath, ICollection<LogEventInfo>? startupLog = null)
        : this(filePath, new StartupLog(s_logger, startupLog))
    { }

    private WadToolSettingsStore(string filePath, StartupLog log)
        : base(filePath, CreateFormat(), log.Warn)
        => _log = log;

    /// <summary>
    /// Gets the steps that bring an older file up to the current shape. The version of the file is the number of steps; the first step takes a file
    /// that was written before it carried a version.
    /// </summary>
    /// <remarks>Version 1 is the first shape, so its step changes nothing. A later change of the shape appends a step.</remarks>
    public static IReadOnlyList<Action<JsonObject>> Upgrades { get; } = [static _ => { }];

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
    public static WadToolSettingsStore Open(string filePath, Func<WadToolSettings> readLegacy, ICollection<LogEventInfo>? startupLog = null)
    {
        var store = new WadToolSettingsStore(filePath, startupLog);
        store.Load(readLegacy);

        return store;
    }

    private static JsonRecordFormat<WadToolSettings> CreateFormat() => new()
    {
        ProgramName = "WadTool",
        CreateDefaults = static () => new WadToolSettings(),
        Normalize = Normalize,
        Upgrades = Upgrades,

        // Two instances add recent files or turn on extensions at the same time: a merge keeps what each added, and not only the list of the one that saved last.
        SetValuedProperties = ["recentFiles", "extensionsTurnedOn"],
        SetAside = static path => UnreadableFile.SetAside(path)
    };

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
            Rendering3DBackend = settings.Rendering3DBackend is "OpenGL" or "DX11" ? settings.Rendering3DBackend : "Vulkan",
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
            RecentFiles = settings.RecentFiles ?? [],
            ExtensionsTurnedOn = settings.ExtensionsTurnedOn ?? [],
            ExtensionsHiddenInStatusBar = settings.ExtensionsHiddenInStatusBar ?? [],
            ExtensionOptions = settings.ExtensionOptions ?? s_defaults.ExtensionOptions,
            ExtensionWindows = settings.ExtensionWindows ?? s_defaults.ExtensionWindows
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
}
