#nullable enable

using System;
using System.Numerics;
using System.Windows.Media;

namespace TombEditor.Features.Dialogs.EventSetEditor;

/// <summary>Converts the normalized colors of event nodes, links and arguments to WPF colors, rounding each channel to the nearest byte.</summary>
internal static class ColorConversion
{
    /// <summary>Converts a color with channels from 0 to 1 to an opaque WPF color.</summary>
    public static Color ToColor(Vector3 color)
        => Color.FromRgb(ToByte(color.X), ToByte(color.Y), ToByte(color.Z));

    /// <summary>Converts a color with channels from 0 to 1 to a WPF color with the given opacity from 0 to 1.</summary>
    public static Color ToColor(Vector3 color, double opacity)
        => Color.FromArgb(ToByte(opacity), ToByte(color.X), ToByte(color.Y), ToByte(color.Z));

    // A channel from 0 to 1 as a byte, rounded to the nearest and clamped.
    private static byte ToByte(double value)
        => (byte)Math.Clamp(Math.Round(value * 255.0), 0.0, 255.0);
}
