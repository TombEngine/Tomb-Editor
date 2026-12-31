#nullable enable

using DarkUI.WPF;
using DarkUI.WPF.Theming;
using System.Windows;
using System.Windows.Media;

namespace TombEditor.Features.Map2D;

/// <summary>
/// The colors of the theme, all of them opaque, that the palette of the 2D map is made from.
/// </summary>
/// <param name="Surface">The face of the panels around the map.</param>
/// <param name="Text">The text on that face.</param>
/// <param name="Focus">The color that marks what the user works on.</param>
internal readonly record struct Map2DThemeColors(Color Surface, Color Text, Color Focus)
{
    /// <summary>Reads the colors of the theme that is applied now.</summary>
    /// <param name="scope">The element that draws, or <see langword="null"/> for the resources of the application.</param>
    /// <returns>The colors.</returns>
    public static Map2DThemeColors Read(FrameworkElement? scope = null)
    {
        Color surface = ThemeTokens.Color("Color_Surface", scope);

        // A VS Code theme can give a text or a focus color that is not opaque.
        return new(
            surface,
            ThemeResolver.ComposeOver(ThemeTokens.Color("Color_Text", scope), surface),
            ThemeResolver.ComposeOver(ThemeTokens.Color("Color_Focus", scope), surface));
    }
}
