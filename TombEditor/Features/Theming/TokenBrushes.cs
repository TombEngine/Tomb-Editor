#nullable enable

using System;
using System.Windows;
using System.Windows.Media;

namespace TombEditor.Features.Theming;

/// <summary>
/// Resolves DarkUI.WPF token brushes for code that draws with a <see cref="DrawingContext"/> and so cannot use a
/// <c>DynamicResource</c>. A caller keeps what it resolves and resolves again when the theme changes
/// (<c>ThemeManager.ThemeDefinitionChanged</c>).
/// </summary>
public static class TokenBrushes
{
    /// <summary>
    /// Returns a frozen solid brush with the colour of a token brush, optionally more transparent.
    /// </summary>
    /// <param name="key">The token brush key, such as <c>Brush_Border_Strong</c>.</param>
    /// <param name="opacity">A factor for the alpha of the token colour.</param>
    /// <returns>The brush, or a transparent brush when the application has no such resource.</returns>
    public static SolidColorBrush Get(string key, double opacity = 1.0)
    {
        var color = Application.Current?.TryFindResource(key) is SolidColorBrush brush ? brush.Color : Colors.Transparent;

        if (opacity < 1.0)
            color.A = (byte)Math.Round(color.A * Math.Clamp(opacity, 0.0, 1.0));

        var result = new SolidColorBrush(color);
        result.Freeze();
        return result;
    }

    /// <summary>
    /// Returns a frozen pen with the colour of a token brush, optionally more transparent.
    /// </summary>
    /// <param name="key">The token brush key, such as <c>Brush_Border_Strong</c>.</param>
    /// <param name="thickness">The pen thickness.</param>
    /// <param name="opacity">A factor for the alpha of the token colour.</param>
    public static Pen GetPen(string key, double thickness, double opacity = 1.0)
    {
        var pen = new Pen(Get(key, opacity), thickness);
        pen.Freeze();
        return pen;
    }
}
