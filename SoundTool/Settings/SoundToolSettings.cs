#nullable enable

using System.Collections.Frozen;
using System.Collections.Generic;
using System.Text.Json.Serialization;
using TombLib.Utils;

namespace SoundTool.Settings;

/// <summary>
/// What SoundTool keeps between runs, in <c>SoundToolSettings.json</c> of its user data folder. The record is immutable: a change makes a copy
/// with <see cref="ISoundToolSettingsStore.Update"/>.
/// </summary>
/// <remarks>
/// The defaults are those of the earlier XML configuration (<c>ConfigurationBase</c>). The file carries a version, which the store writes and
/// reads (<see cref="SoundToolSettingsStore.Upgrades"/>), so a later change of the shape adds an upgrade step.
/// </remarks>
public sealed record SoundToolSettings
{
    /// <summary>The most recent files that the list keeps.</summary>
    public const int MaxRecentFiles = RecentFileList.DefaultMaxCount;

    /// <summary>Gets the path of the Tomb Editor project (<c>.prj2</c>) that gives the sample paths and the preview, or an empty string for none.</summary>
    public string ReferenceProject { get; init; } = string.Empty;

    /// <summary>Gets the path of the sound catalog that was opened last.</summary>
    public string LastCatalogPath { get; init; } = string.Empty;

    /// <summary>Gets the folder of the samples of the last MAIN.SFX that was built or unpacked.</summary>
    public string LastMainSfxSamplePath { get; init; } = string.Empty;

    /// <summary>Gets the path of the last MAIN.SFX that was built or unpacked.</summary>
    public string LastMainSfxPath { get; init; } = "MAIN";

    /// <summary>Gets a value indicating whether a second SoundTool may run beside the first.</summary>
    public bool AllowMultipleInstances { get; init; }

    /// <summary>Gets the id of the color theme (<c>darkui.dark</c>, a bundled theme or a file of the user themes), or <see langword="null"/> until a theme is chosen, which means Dark.</summary>
    public string? ColorThemeId { get; init; }

    /// <summary>Gets the place and size of the main window.</summary>
    public SoundToolWindowPlacement Window { get; init; } = new();

    /// <summary>Gets the name of the lowest level that the log writes (<c>Trace</c>, <c>Debug</c>, <c>Info</c>, <c>Warn</c>, <c>Error</c>, <c>Fatal</c> or <c>Off</c>).</summary>
    public string LogMinLevel { get; init; } = "Debug";

    /// <summary>Gets a value indicating whether the log is written to a file.</summary>
    public bool LogWriteToFile { get; init; } = true;

    /// <summary>Gets the number of old log files that are kept; zero keeps none.</summary>
    /// <remarks>The name in the file is new: under the old one, every file holds the 0 that was the default, which nobody chose.</remarks>
    [JsonPropertyName("oldLogCount")]
    public int LogArchiveCount { get; init; } = Logging.DefaultArchiveCount;

    /// <summary>
    /// Gets the catalogs that were saved or opened last, each with the time of that opening, at most <see cref="MaxRecentFiles"/>. The list is a set for the merge of two instances, which
    /// keeps no order, so the time in each entry carries it (see <see cref="RecentFileList"/>); the program shows the newest first.
    /// </summary>
    public IReadOnlyList<RecentFileEntry> RecentFiles { get; init; } = [];

    /// <summary>Gets the ids of the extensions that the user turned on.</summary>
    public IReadOnlyList<string> ExtensionsTurnedOn { get; init; } = [];

    /// <summary>Gets the ids of the extensions whose item in the status bar the user has hidden.</summary>
    public IReadOnlyList<string> ExtensionsHiddenInStatusBar { get; init; } = [];

    /// <summary>Gets the options of the extensions that differ from their defaults, as texts under the id of the extension and the name of the option.</summary>
    public IReadOnlyDictionary<string, string> ExtensionOptions { get; init; } = FrozenDictionary<string, string>.Empty;

    /// <summary>Gets where the panels and windows of the extensions were and which panels were open, as texts by the key of each.</summary>
    public IReadOnlyDictionary<string, string> ExtensionWindows { get; init; } = FrozenDictionary<string, string>.Empty;
}

/// <summary>
/// The place of the main window in the pixels of the virtual desktop, and its size in device-independent units, as they were when the window closed.
/// </summary>
/// <param name="Left">The left edge, negative on a monitor left of the main one, or <see langword="null"/> when the window never closed, so the system chooses the place.</param>
/// <param name="Top">The top edge, negative on a monitor above the main one, or <see langword="null"/> when the window never closed.</param>
/// <param name="Width">The width of the window in its normal state.</param>
/// <param name="Height">The height of the window in its normal state.</param>
/// <param name="IsMaximized">Whether the window was maximized.</param>
public sealed record SoundToolWindowPlacement(int? Left = null, int? Top = null, int Width = 810, int Height = 520, bool IsMaximized = false);
