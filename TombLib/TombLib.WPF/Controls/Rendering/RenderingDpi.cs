using System;
using System.Windows.Media;
using TombLib.Rendering.Graphics.Text;

namespace TombLib.WPF.Controls.Rendering;

/// <summary>Converts viewport overlay settings to physical pixels on the current monitor.</summary>
public static class RenderingDpi
{
    public static OverlayFont GetOverlayFont(Visual viewport, string family, int size, bool bold)
    {
        double scale = VisualTreeHelper.GetDpi(viewport).DpiScaleY;
        float pixels = (float)Math.Round((size > 0 ? size : 16) * scale);
        return new OverlayFont(family, pixels, bold);
    }
}
