#nullable enable

using NLog;
using System;
using System.Collections.Generic;
using TombLib.Theming.Wpf;
using TombLib.Utils;

namespace WadTool.Settings;

/// <summary>
/// Makes the first <c>WadToolSettings.json</c> from what the earlier versions kept: the XML configuration (<see cref="Configuration"/>) and the
/// list of recent files of the application settings (<c>Properties.Settings.RecentProjects</c>).
/// </summary>
/// <remarks>
/// The migration only reads. The old files stay where they are, so a downgrade still finds them. <see cref="FromLegacy"/> takes its inputs as
/// parameters, so the rule is testable without a file.
/// </remarks>
public static class WadToolSettingsMigration
{
    private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

    /// <summary>Reads the settings of the earlier versions that are installed for this user and converts them.</summary>
    /// <param name="startupLog">Receives the warnings, which happen before the log is configured, or <see langword="null"/> to log them at once.</param>
    /// <param name="loadConfiguration">Loads the XML configuration, or <see langword="null"/> for its own loader; a test gives one that fails.</param>
    /// <param name="readRecentFiles">Reads the recent files of the earlier versions, or <see langword="null"/> for the application settings; a test gives its own list.</param>
    /// <returns>The settings; the defaults for what the earlier versions left nothing of or cannot be read.</returns>
    /// <remarks>
    /// The XML configuration is read through its own loader (<c>LoadOrUseDefault</c>), which knows where the file is. That loader is not a pure read: it creates the
    /// folder of the settings and copies the file of an old install into it, so on a read-only install folder it throws. Any failure of the migration is logged,
    /// and the defaults apply, so the first start never crashes on it.
    /// </remarks>
    public static WadToolSettings ReadInstalled(
        ICollection<LogEventInfo>? startupLog = null,
        Func<Configuration>? loadConfiguration = null,
        Func<IEnumerable<string>?>? readRecentFiles = null)
    {
        Configuration configuration;

        try
        {
            configuration = loadConfiguration?.Invoke() ?? new Configuration().LoadOrUseDefault<Configuration>(startupLog);
        }
        catch (Exception exception) when (!WadToolSettingsStore.IsCritical(exception))
        {
            Warn(startupLog, exception, "The XML configuration of the earlier versions cannot be read; its defaults apply.");

            configuration = new Configuration();
        }

        return FromLegacy(configuration, ReadRecentFiles(startupLog, readRecentFiles));
    }

    /// <summary>Converts the old settings.</summary>
    /// <param name="configuration">The XML configuration of the earlier versions, or its defaults. It is not changed.</param>
    /// <param name="recentFiles">The recent files of the earlier versions, newest first, or <see langword="null"/> for none.</param>
    /// <param name="nowUtc">The time that the newest recent file gets, or <see langword="null"/> for the time now; the older files fall by one second each, so their order is kept.</param>
    /// <returns>The settings, with the values that the old configuration held.</returns>
    public static WadToolSettings FromLegacy(Configuration configuration, IEnumerable<string>? recentFiles, DateTime? nowUtc = null)
    {
        return WadToolSettingsMapper.FromConfiguration(configuration) with
        {
            LogArchiveCount = Logging.ArchiveCountFromEarlierVersion(configuration.Log_ArchiveN),

            // The brightness of the earliest versions is a theme now: a dimmed Dark becomes Black (the rule of Configuration.MigrateLegacyBrightness, without changing the argument).
            ColorThemeId = LegacyThemeMigration.FromDarkBrightness(configuration.UI_ColorTheme, configuration.UI_FormColor_Brightness),
            RecentFiles = RecentFileList.FromNewestFirst(recentFiles, nowUtc ?? DateTime.UtcNow, WadToolSettings.MaxRecentFiles)
        };
    }

    // A damaged user.config must not stop the first start of the new version: the recent files are a convenience.
    private static IEnumerable<string>? ReadRecentFiles(ICollection<LogEventInfo>? startupLog, Func<IEnumerable<string>?>? readRecentFiles)
    {
        try
        {
            return readRecentFiles is null ? Properties.Settings.Default.RecentProjects : readRecentFiles();
        }
        catch (Exception exception) when (!WadToolSettingsStore.IsCritical(exception))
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
