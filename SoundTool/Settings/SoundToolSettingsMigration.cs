#nullable enable

using NLog;
using System;
using System.Collections.Generic;
using TombLib.Theming.Wpf;
using TombLib.Utils;

namespace SoundTool.Settings;

/// <summary>
/// Makes the first <c>SoundToolSettings.json</c> from what the earlier versions kept: the XML configuration (<see cref="Configuration"/>) and the
/// list of recent files of the application settings (<c>Properties.Settings.RecentProjects</c>).
/// </summary>
/// <remarks>
/// The migration only reads. The old files stay where they are, so a downgrade still finds them. <see cref="FromLegacy"/> takes its inputs as
/// parameters, so the rule is testable without a file.
/// </remarks>
public static class SoundToolSettingsMigration
{
    private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

    /// <summary>Reads the settings of the earlier versions that are installed for this user and converts them.</summary>
    /// <param name="startupLog">Receives the warnings, which happen before the log is configured, or <see langword="null"/> to log them at once.</param>
    /// <param name="loadConfiguration">Loads the XML configuration, or <see langword="null"/> for its own loader; a test gives one that fails.</param>
    /// <returns>The settings; the defaults when the earlier versions left nothing or cannot be read.</returns>
    /// <remarks>
    /// The XML configuration is read through its own loader (<c>LoadOrUseDefault</c>), which knows where the file is and migrates its brightness setting. That loader is not a pure read:
    /// it creates the <c>Configs</c> folder of the program folder and moves an old configuration file into it, so on a read-only install folder it throws. Any failure of the migration is logged,
    /// and the defaults apply, so the first start never crashes on it.
    /// </remarks>
    public static SoundToolSettings ReadInstalled(ICollection<LogEventInfo>? startupLog = null, Func<Configuration>? loadConfiguration = null)
    {
        Configuration configuration;

        try
        {
            configuration = loadConfiguration?.Invoke() ?? new Configuration().LoadOrUseDefault<Configuration>(startupLog);
        }
        catch (Exception exception) when (!SoundToolSettingsStore.IsCritical(exception))
        {
            Warn(startupLog, exception, "The XML configuration of the earlier versions cannot be read; the defaults apply.");

            return new SoundToolSettings();
        }

        return FromLegacy(configuration, ReadRecentFiles(startupLog));
    }

    /// <summary>Converts the old settings.</summary>
    /// <param name="configuration">The XML configuration of the earlier versions, or its defaults.</param>
    /// <param name="recentFiles">The recent files of the earlier versions, newest first, or <see langword="null"/> for none.</param>
    /// <param name="nowUtc">The time that the newest recent file gets, or <see langword="null"/> for the time now; the older files fall by one second each, so their order is kept.</param>
    /// <returns>The settings, with the values that the old configuration held.</returns>
    public static SoundToolSettings FromLegacy(Configuration configuration, IEnumerable<string>? recentFiles, DateTime? nowUtc = null)
    {
        var position = configuration.Window_FormMain_Position;
        var size = configuration.Window_FormMain_Size;

        // A place on a monitor left of the main one or above it is negative; only (-1,-1) means that the window was never moved.
        bool hasPosition = position.X != -1 || position.Y != -1;

        return new SoundToolSettings
        {
            ReferenceProject = configuration.SoundTool_ReferenceProject,
            LastCatalogPath = configuration.SoundTool_LastCatalogPath,
            LastMainSfxSamplePath = configuration.SoundTool_LastMainSFXSamplePath,
            LastMainSfxPath = configuration.SoundTool_LastMainSFXPath,
            AllowMultipleInstances = configuration.SoundTool_AllowMultipleInstances,

            // The brightness of the earliest versions is a theme now: a dimmed Dark becomes Black.
            ColorThemeId = LegacyThemeMigration.FromDarkBrightness(configuration.UI_ColorTheme, configuration.UI_FormColor_Brightness),

            Window = new SoundToolWindowPlacement(
                hasPosition ? position.X : null,
                hasPosition ? position.Y : null,
                size.Width,
                size.Height,
                configuration.Window_FormMain_Maximized),

            LogMinLevel = configuration.Log_MinLevel.Name,
            LogWriteToFile = configuration.Log_WriteToFile,
            LogArchiveCount = Logging.ArchiveCountFromEarlierVersion(configuration.Log_ArchiveN),
            RecentFiles = RecentFileList.FromNewestFirst(recentFiles, nowUtc ?? DateTime.UtcNow, SoundToolSettings.MaxRecentFiles)
        };
    }

    // A damaged user.config must not stop the first start of the new version: the recent files are a convenience.
    private static List<string>? ReadRecentFiles(ICollection<LogEventInfo>? startupLog)
    {
        try
        {
            return Properties.Settings.Default.RecentProjects;
        }
        catch (Exception exception) when (!SoundToolSettingsStore.IsCritical(exception))
        {
            Warn(startupLog, exception, "The list of recent files of the earlier versions cannot be read; it starts empty.");

            return null;
        }
    }

    private static void Warn(ICollection<LogEventInfo>? startupLog, Exception exception, string message)
    {
        if (startupLog is null)
            s_logger.Warn(exception, message);
        else
            startupLog.Add(new LogEventInfo(LogLevel.Warn, s_logger.Name, null, message, null, exception));
    }
}
