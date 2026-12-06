using System.Windows.Media;

namespace DarkUI.WPF.Tests.Infrastructure;

/// <summary>
/// The WCAG 2 contrast ratio of two opaque colours, the same arithmetic as <c>TombLib.WPF.Theming.ColorContrast</c> (DarkUI.WPF.Tests does not
/// reference TombLib).
/// </summary>
internal static class WcagContrast
{
    /// <summary>Gets the contrast ratio of two opaque colours, from 1.0 to 21.0.</summary>
    /// <param name="first">The first colour.</param>
    /// <param name="second">The second colour.</param>
    /// <returns>The ratio of the lighter to the darker colour.</returns>
    public static double Ratio(Color first, Color second)
    {
        double a = Luminance(first);
        double b = Luminance(second);

        return (Math.Max(a, b) + 0.05) / (Math.Min(a, b) + 0.05);
    }

    private static double Luminance(Color color)
        => (0.2126 * Linearize(color.R)) + (0.7152 * Linearize(color.G)) + (0.0722 * Linearize(color.B));

    private static double Linearize(byte channel)
    {
        double value = channel / 255.0;

        return value <= 0.03928 ? value / 12.92 : Math.Pow((value + 0.055) / 1.055, 2.4);
    }
}
