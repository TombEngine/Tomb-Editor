#nullable enable

using NLog;
using System;
using System.Collections.Generic;
using System.Configuration;
using System.Linq;
using TombLib.Theming.Wpf;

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
    /// <returns>The settings; the defaults when the earlier versions left nothing.</returns>
    /// <remarks>
    /// The XML configuration is read through its own loader (<c>LoadOrUseDefault</c>), which knows where the file is and migrates its brightness setting.
    /// </remarks>
    public static SoundToolSettings ReadInstalled()
    {
        var configuration = new Configuration().LoadOrUseDefault<Configuration>();

        return FromLegacy(configuration, ReadRecentFiles());
    }

    /// <summary>Converts the old settings.</summary>
    /// <param name="configuration">The XML configuration of the earlier versions, or its defaults.</param>
    /// <param name="recentFiles">The recent files of the earlier versions, newest first, or <see langword="null"/> for none.</param>
    /// <returns>The settings, with the values that the old configuration held.</returns>
    public static SoundToolSettings FromLegacy(Configuration configuration, IEnumerable<string>? recentFiles)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        var position = configuration.Window_FormMain_Position;
        var size = configuration.Window_FormMain_Size;
        bool hasPosition = position.X >= 0 && position.Y >= 0;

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
            LogArchiveCount = configuration.Log_ArchiveN,
            RecentFiles = [.. (recentFiles ?? []).Where(static file => !string.IsNullOrWhiteSpace(file)).Take(SoundToolSettings.MaxRecentFiles)]
        };
    }

    // A damaged user.config must not stop the first start of the new version: the recent files are a convenience.
    private static List<string>? ReadRecentFiles()
    {
        try
        {
            return Properties.Settings.Default.RecentProjects;
        }
        catch (ConfigurationErrorsException exception)
        {
            s_logger.Warn(exception, "The list of recent files of the earlier versions cannot be read; it starts empty.");

            return null;
        }
    }
}
