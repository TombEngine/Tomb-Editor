using DarkUI.WPF.Theming.VsCode;
using Nickelony.CodeKit.ColorThemes;
using System.Diagnostics.CodeAnalysis;

namespace TombLib.Theming.Wpf;

/// <summary>
/// Maps the <c>uiTheme</c> of a Visual Studio Code extension to the kind of a colour theme, and the kind of CodeKit to the kind of VS Code.
/// </summary>
internal static class ThemeKinds
{
    /// <summary>
    /// Maps a <c>uiTheme</c> value.
    /// </summary>
    /// <param name="uiTheme">One of <c>vs</c>, <c>vs-dark</c>, <c>hc-black</c> and <c>hc-light</c>.</param>
    /// <param name="kind">The kind.</param>
    /// <returns><see langword="true"/> when the value is one of the four.</returns>
    public static bool TryParse(string? uiTheme, [NotNullWhen(true)] out ColorThemeKind? kind)
    {
        kind = uiTheme switch
        {
            "vs" => ColorThemeKind.Light,
            "vs-dark" => ColorThemeKind.Dark,
            "hc-black" => ColorThemeKind.HighContrast,
            "hc-light" => ColorThemeKind.HighContrastLight,
            _ => null
        };

        return kind is not null;
    }

    /// <summary>
    /// Maps the kind of CodeKit to the kind of VS Code that the chrome resolves its defaults from.
    /// </summary>
    /// <param name="kind">The kind of the CodeKit theme.</param>
    /// <returns>The kind; the high-contrast kind of CodeKit is the high-contrast dark kind of VS Code.</returns>
    public static VsCodeThemeKind ToVsCode(ColorThemeKind kind)
        => kind switch
        {
            ColorThemeKind.Light => VsCodeThemeKind.Light,
            ColorThemeKind.HighContrast => VsCodeThemeKind.HighContrastDark,
            ColorThemeKind.HighContrastLight => VsCodeThemeKind.HighContrastLight,
            _ => VsCodeThemeKind.Dark
        };
}
