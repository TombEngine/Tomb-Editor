#nullable enable

using DarkUI.WPF.Theming;
using TombLib.Theming.Wpf;

namespace TombEditor.Settings;

/// <summary>
/// Turns the theme elements of the old XML configuration into a theme id for the import of the settings (<see cref="LegacyThemeResolver"/>), by the rules of
/// <see cref="Configuration.MigrateLegacyColorTheme"/> and <see cref="Configuration.MigrateLegacyBrightness"/>.
/// </summary>
internal static class LegacyThemeChoice
{
    /// <summary>
    /// Gets the theme id of an old configuration.
    /// </summary>
    /// <param name="colorTheme">The text of <c>UI_ColorTheme</c>, or <see langword="null"/> when the file has none.</param>
    /// <param name="legacyPaletteName">The text of <c>UI_WpfTheme</c>, the palette of the earliest versions, or <see langword="null"/>.</param>
    /// <param name="legacyBrightness">The text of <c>UI_FormColor_Brightness</c>, or <see langword="null"/>.</param>
    /// <returns>The theme id, or <see langword="null"/> for the default theme.</returns>
    public static string? Resolve(string? colorTheme, string? legacyPaletteName, string? legacyBrightness)
        => LegacyThemeMigration.FromDarkBrightness(colorTheme ?? BuiltInThemes.FromLegacyName(legacyPaletteName)?.Id, legacyBrightness);
}
