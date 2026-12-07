#nullable enable

using System;
using System.Threading.Tasks;
using TombLib.Theming.Wpf;

namespace SoundTool.Services;

/// <summary>Keeps the choice of the colour theme in the configuration of the application.</summary>
public static class ConfigurationThemeStore
{
    /// <summary>Makes the store of the theme choice: it reads and writes <see cref="Configuration.UI_ColorTheme"/>.</summary>
    /// <param name="configuration">The configuration of the application.</param>
    /// <param name="save">Writes the configuration to its file; <see langword="null"/> calls <c>SaveTry</c>.</param>
    /// <returns>The store.</returns>
    public static IThemeSelectionStore Create(Configuration configuration, Action? save = null)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        return ThemeSelectionStore.FromDelegates(
            () => configuration.UI_ColorTheme,
            (id, _) =>
            {
                configuration.UI_ColorTheme = id;

                if (save is null)
                    configuration.SaveTry();
                else
                    save();

                return ValueTask.CompletedTask;
            });
    }
}
