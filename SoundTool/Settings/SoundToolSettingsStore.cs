#nullable enable

using Nickelony.Toolkit.Settings;
using NLog;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization.Metadata;

namespace SoundTool.Settings;

/// <summary>
/// Keeps <see cref="SoundToolSettings"/> in a JSON file over <see cref="JsonSettingsStore{T}"/> of the Toolkit (the parse, the defaults and the atomic write).
/// </summary>
/// <remarks>
/// <para>
/// A file that is not valid settings JSON is set aside as <c>.corrupt</c> and the defaults apply, so a damaged file never keeps the program from
/// starting. A file that cannot be read now (in use, access denied) leaves the defaults in force for this run and is never written over.
/// </para>
/// <para>
/// When the file does not exist, <see cref="Open"/> asks for the settings of the earlier versions once and writes them as the first file.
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

    private readonly JsonSettingsStore<SoundToolSettings> _store;

    /// <summary>
    /// Initializes a new instance of the <see cref="SoundToolSettingsStore"/> class over a file that is not read until <see cref="Open"/>.
    /// </summary>
    /// <param name="filePath">The path of the settings file.</param>
    public SoundToolSettingsStore(string filePath)
    {
        _store = new JsonSettingsStore<SoundToolSettings>(
            filePath,
            (JsonTypeInfo<SoundToolSettings>)s_options.GetTypeInfo(typeof(SoundToolSettings)),
            static () => new SoundToolSettings(),
            Normalize,
            new JsonSettingsStoreOptions { Upgrades = Upgrades });
    }

    /// <summary>
    /// Gets the steps that bring an older file up to the current shape. The version of the file is the number of steps; the first step takes a file
    /// that was written before it carried a version.
    /// </summary>
    /// <remarks>Version 1 is the first shape, so its step changes nothing. A later change of the shape appends a step.</remarks>
    public static IReadOnlyList<Action<JsonObject>> Upgrades { get; } = [static _ => { }];

    /// <inheritdoc />
    public SoundToolSettings Current => _store.Current;

    /// <summary>Gets the path of the settings file.</summary>
    public string FilePath => _store.FilePath;

    /// <summary>
    /// Opens the settings file, and makes it from the earlier settings when it does not exist yet.
    /// </summary>
    /// <param name="filePath">The path of the settings file.</param>
    /// <param name="readLegacy">Reads the settings of the earlier versions; it runs only when the file is missing.</param>
    /// <returns>The store, loaded.</returns>
    public static SoundToolSettingsStore Open(string filePath, Func<SoundToolSettings> readLegacy)
    {
        ArgumentNullException.ThrowIfNull(readLegacy);

        var store = new SoundToolSettingsStore(filePath);
        var load = store._store.Load();

        switch (load.Outcome)
        {
            case JsonSettingsLoadOutcome.Missing:
                store.WriteMigrated(readLegacy);
                break;

            case JsonSettingsLoadOutcome.Rejected:
                s_logger.Warn(load.Exception, "The settings file {0} is not valid ({1}); it is set aside and the defaults apply.", filePath, load.RejectionReason);
                store.SetAsideAndReload();
                break;

            case JsonSettingsLoadOutcome.Failed:
                s_logger.Warn(load.Exception, "The settings file {0} cannot be read now; the defaults apply and the file is left as it is.", filePath);
                break;
        }

        return store;
    }

    /// <inheritdoc />
    public void Update(Func<SoundToolSettings, SoundToolSettings> change)
    {
        ArgumentNullException.ThrowIfNull(change);

        var result = _store.Update(change);

        if (result.Outcome is not (JsonSettingsSaveOutcome.Saved or JsonSettingsSaveOutcome.Merged))
            s_logger.Warn(result.Exception, "The settings file {0} could not be written ({1}).", FilePath, result.Outcome);
    }

    private static SoundToolSettings Normalize(SoundToolSettings settings)
        => settings with
        {
            LogMinLevel = s_logLevels.TryGetValue(settings.LogMinLevel ?? string.Empty, out string? level) ? level : "Debug",
            LogArchiveCount = Math.Max(0, settings.LogArchiveCount),
            RecentFiles = [.. (settings.RecentFiles ?? []).Where(static file => !string.IsNullOrWhiteSpace(file)).Distinct(StringComparer.OrdinalIgnoreCase).Take(SoundToolSettings.MaxRecentFiles)],
            Window = settings.Window ?? new SoundToolWindowPlacement()
        };

    private void WriteMigrated(Func<SoundToolSettings> readLegacy)
    {
        var result = _store.Save(readLegacy());

        if (result.Outcome is not JsonSettingsSaveOutcome.Saved)
            s_logger.Warn(result.Exception, "The migrated settings could not be written to {0} ({1}).", FilePath, result.Outcome);
    }

    private void SetAsideAndReload()
    {
        try
        {
            File.Move(FilePath, FilePath + ".corrupt", overwrite: true);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            s_logger.Warn(exception, "The unreadable settings file could not be set aside.");
            return;
        }

        _ = _store.Load();
    }
}
