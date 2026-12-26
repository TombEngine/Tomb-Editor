using System;
using System.Windows.Media;
using TombLib.Rendering.Graphics.Text;

namespace TombLib.WPF.Controls.Rendering;

/// <summary>Converts viewport overlay settings to physical pixels on the current monitor.</summary>
public static class RenderingDpi
{
    /// <summary>Gets how many physical pixels one unit of the current monitor has.</summary>
    public static float GetScale(Visual viewport)
        => (float)VisualTreeHelper.GetDpi(viewport).DpiScaleY;

    public static OverlayFont GetOverlayFont(Visual viewport, string family, int size, bool bold)
    {
        float pixels = MathF.Round((size > 0 ? size : 16) * GetScale(viewport));
        return new OverlayFont(family, pixels, bold);
    }
}
