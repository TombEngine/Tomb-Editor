using System;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Numerics;

namespace TombEditor.Settings;

/// <summary>
/// Writes a color of the view as text and reads it back: <c>#RRGGBB</c> for an opaque color, <c>#RRGGBBAA</c> otherwise, each channel one of 256 steps.
/// </summary>
/// <remarks>
/// The editor keeps a color as four channels from 0 to 1. The Options window and the color picker make every channel a step of 1/255, so the text keeps those
/// colors exactly; a channel between two steps (only a hand edit of the old configuration makes one) takes the nearest step.
/// </remarks>
public static class ColorText
{
    /// <summary>
    /// Writes a color.
    /// </summary>
    /// <param name="color">The channels red, green, blue and alpha, from 0 to 1; a channel outside is clamped.</param>
    /// <returns>The text, such as <c>#FF8400</c>.</returns>
    public static string Format(Vector4 color)
    {
        byte alpha = ToByte(color.W);
        string rgb = string.Create(CultureInfo.InvariantCulture, $"#{ToByte(color.X):X2}{ToByte(color.Y):X2}{ToByte(color.Z):X2}");

        return alpha == 255 ? rgb : rgb + alpha.ToString("X2", CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// Reads a color.
    /// </summary>
    /// <param name="text">The text: <c>#RRGGBB</c> or <c>#RRGGBBAA</c>, in hexadecimal digits of any case.</param>
    /// <param name="color">The channels from 0 to 1, each the step divided by 255.</param>
    /// <returns>Whether the text is a color.</returns>
    public static bool TryParse([NotNullWhen(true)] string? text, out Vector4 color)
    {
        color = default;

        if (text is null || text.Length is not (7 or 9) || text[0] != '#')
            return false;

        if (!uint.TryParse(text.AsSpan(1), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out uint value))
            return false;

        uint rgba = text.Length == 7 ? (value << 8) | 0xFF : value;

        // The division is the one of the default colors of the editor (a vector of steps divided by 255), so a default reads back as the same numbers.
        color = new Vector4((rgba >> 24) & 0xFF, (rgba >> 16) & 0xFF, (rgba >> 8) & 0xFF, rgba & 0xFF) / 255.0f;

        return true;
    }

    private static byte ToByte(float channel)
        => (byte)Math.Clamp((int)MathF.Round(channel * 255.0f), 0, 255);
}
