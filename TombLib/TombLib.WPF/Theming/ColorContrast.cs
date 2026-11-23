using System;
using System.Windows.Media;

namespace TombLib.WPF.Theming;

/// <summary>
/// The WCAG contrast of two colours: the one definition that the code and the tests of the themes share.
/// </summary>
public static class ColorContrast
{
    /// <summary>
    /// Gets the relative luminance of a colour, as WCAG 2 defines it (sRGB channels linearized, then weighted).
    /// </summary>
    /// <param name="color">The colour; its alpha is ignored.</param>
    /// <returns>The luminance, from 0 (black) to 1 (white).</returns>
    public static double GetLuminance(Color color)
        => (0.2126 * Linearize(color.R)) + (0.7152 * Linearize(color.G)) + (0.0722 * Linearize(color.B));

    /// <summary>
    /// Gets the WCAG contrast ratio of two colours.
    /// </summary>
    /// <param name="first">One colour.</param>
    /// <param name="second">The other colour; the order makes no difference.</param>
    /// <returns>The ratio, from 1 (the same colour) to 21 (black on white).</returns>
    public static double GetRatio(Color first, Color second)
    {
        double a = GetLuminance(first);
        double b = GetLuminance(second);

        return (Math.Max(a, b) + 0.05) / (Math.Min(a, b) + 0.05);
    }

    private static double Linearize(byte channel)
    {
        double value = channel / 255.0;

        return value <= 0.03928 ? value / 12.92 : Math.Pow((value + 0.055) / 1.055, 2.4);
    }
}
