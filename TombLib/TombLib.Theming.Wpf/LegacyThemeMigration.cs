using DarkUI.WPF.Theming;
using System;
using System.Globalization;

namespace TombLib.Theming.Wpf;

/// <summary>
/// Turns the theme settings of older versions into a theme id, once, when an application reads its configuration.
/// </summary>
public static class LegacyThemeMigration
{
    /// <summary>
    /// The highest stored brightness, in percent, that becomes the Black theme. The old option ran from 50 to 100 percent; a user who dimmed to the middle or below
    /// wanted a black theme, and a user who dimmed slightly is closest to Dark.
    /// </summary>
    public const float BlackThreshold = 75.0f;

    /// <summary>
    /// Gets the theme id that replaces the UI brightness option of older versions, which dimmed the built-in Dark theme.
    /// </summary>
    /// <param name="storedThemeId">The theme id that the configuration holds; <see langword="null"/> or empty when no theme was chosen, which is Dark.</param>
    /// <param name="legacyBrightness">The text of the stored brightness in percent, as the configuration wrote it (invariant culture), or <see langword="null"/> when there is none.</param>
    /// <returns>
    /// <c>darkui.black</c> when the theme is Dark (or none was chosen) and the brightness is <see cref="BlackThreshold"/> or less; otherwise
    /// <paramref name="storedThemeId"/> unchanged, so a configuration that needs no change is not written.
    /// </returns>
    public static string? FromDarkBrightness(string? storedThemeId, string? legacyBrightness)
    {
        bool isDark = string.IsNullOrWhiteSpace(storedThemeId) || string.Equals(storedThemeId, BuiltInThemes.Dark.Id, StringComparison.OrdinalIgnoreCase);

        if (!isDark || !float.TryParse(legacyBrightness, NumberStyles.Float, CultureInfo.InvariantCulture, out float brightness))
            return storedThemeId;

        return brightness <= BlackThreshold ? BuiltInThemes.Black.Id : storedThemeId;
    }
}
