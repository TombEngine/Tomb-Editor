#nullable enable

using SoundTool.Settings;
using System;
using System.Threading.Tasks;
using TombLib.Theming.Wpf;

namespace SoundTool.Services;

/// <summary>Keeps the choice of the color theme in the settings of the application.</summary>
/// <remarks>The class keeps its name from the XML configuration that held the choice before, so the lines of the program that make the theme options stay as they were.</remarks>
public static class ConfigurationThemeStore
{
    /// <summary>Makes the store of the theme choice: it reads and writes <see cref="SoundToolSettings.ColorThemeId"/>.</summary>
    /// <param name="settings">The settings of the application.</param>
    /// <returns>The store.</returns>
    public static IThemeSelectionStore Create(ISoundToolSettingsStore settings)
    {
        ArgumentNullException.ThrowIfNull(settings);

        return ThemeSelectionStore.FromDelegates(
            () => settings.Current.ColorThemeId,
            (id, _) =>
            {
                settings.Update(current => current with { ColorThemeId = id });

                return ValueTask.CompletedTask;
            });
    }
}
