#nullable enable

using System;
using System.Threading.Tasks;
using TombLib.Theming.Wpf;

namespace WadTool.Settings;

/// <summary>Keeps the choice of the color theme in the settings of the application.</summary>
/// <remarks>The class keeps its name from the XML configuration that held the choice before, so the lines of the program that make the theme options stay as they were.</remarks>
public static class ConfigurationThemeStore
{
    /// <summary>Makes the store of the theme choice: it reads and writes <see cref="Configuration.UI_ColorTheme"/> of the session and saves the session.</summary>
    /// <param name="session">The settings of the application.</param>
    /// <returns>The store.</returns>
    public static IThemeSelectionStore Create(WadToolSettingsSession session)
    {
        ArgumentNullException.ThrowIfNull(session);

        return ThemeSelectionStore.FromDelegates(
            () => session.Configuration.UI_ColorTheme,
            (id, _) =>
            {
                session.Configuration.UI_ColorTheme = id;
                session.Save();

                return ValueTask.CompletedTask;
            });
    }
}
