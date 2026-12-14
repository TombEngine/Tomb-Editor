#nullable enable

using System.Threading.Tasks;
using TombLib.Theming.Wpf;

namespace WadTool.Settings;

/// <summary>Keeps the choice of the color theme in the settings of the application.</summary>
/// <remarks>
/// It takes the place of the delegates that the program built over the XML configuration (<see cref="Configuration.UI_ColorTheme"/>), and has the name that the same class has in the other tools of the suite.
/// The live configuration and the settings of the store both hold the choice.
/// </remarks>
public static class ConfigurationThemeStore
{
    /// <summary>Makes the store of the theme choice: it reads and writes <see cref="Configuration.UI_ColorTheme"/> of the session and saves the session.</summary>
    /// <param name="session">The settings of the application.</param>
    /// <returns>The store.</returns>
    public static IThemeSelectionStore Create(WadToolSettingsSession session)
    {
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
