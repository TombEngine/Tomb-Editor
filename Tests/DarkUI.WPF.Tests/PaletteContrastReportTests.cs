using System.Windows;
using System.Windows.Media;
using DarkUI.WPF.Tests.Infrastructure;
using TestSupport;

namespace DarkUI.WPF.Tests;

/// <summary>
/// The contrast of the text, state and border tokens of the four palettes goes to the contrast report (plan, section 3.6.5, decision O3).
/// Nothing here fails on a ratio: the report is how the new palettes of phase 3b are judged, with its targets of 4.5:1 for body text, 3:1 for
/// muted text and indicators, and 7:1 for text on Black.
/// </summary>
[TestClass]
public class PaletteContrastReportTests
{
    // Text on a surface: body text unless the pair says muted. The first token is the ink, the second the surface.
    private static readonly (string Ink, string Surface, bool Muted)[] s_pairs =
    [
        ("Color_Text", "Color_Background", false),
        ("Color_Text", "Color_Background_Alternative", false),
        ("Color_Text", "Color_Background_Low", false),
        ("Color_Text", "Color_Background_Control", false),
        ("Color_Text", "Color_Background_TextControl", false),
        ("Color_Text", "Color_Background_ColumnHeader", false),
        ("Color_Text", "Color_Background_Defaulted", false),
        ("Color_Text", "Color_Selection_LostFocus", false),
        ("Color_Text_OnHighlight", "Color_Selection", false),
        ("Color_Text_Muted", "Color_Background", true),
        ("Color_Text_Error", "Color_Background", false),
        ("Color_Text_Warning", "Color_Background", false),
        ("Color_Text_Info", "Color_Background", false),
        ("Color_Text_Highlight", "Color_Background", false),
        ("Color_Border", "Color_Background", true),
        ("Color_Highlight", "Color_Background", true)
    ];

    [TestMethod]
    public void TheTextAndIndicatorTokens_AreMeasuredOnTheSurfacesOfEveryPalette()
    {
        int measured = 0;

        foreach (Theme theme in DarkUiTestHost.Themes)
        {
            DarkUiTestHost.WithTheme(theme, () =>
            {
                foreach ((string ink, string surface, bool muted) in s_pairs)
                {
                    Color front = Read(ink);
                    Color back = Read(surface);
                    double target = muted ? ContrastReport.Secondary : theme == Theme.Black ? ContrastReport.OnBlack : ContrastReport.BodyText;

                    ContrastReport.Record("PaletteContrast", $"{ink} on {surface}", theme.ToString(), $"{front} on {back}", Ratio(front, back), target);
                    measured++;
                }
            });
        }

        Assert.AreEqual(s_pairs.Length * DarkUiTestHost.Themes.Length, measured, "Every pair is measured on every palette.");
    }

    [TestMethod]
    public void NoTextToken_HasTheColourOfItsSurface()
    {
        // The defect check that stays hard: a text token equal to its surface cannot be read whatever the target is, and it is a wrong value, not a low ratio.
        var equal = new List<string>();

        foreach (Theme theme in DarkUiTestHost.Themes)
        {
            DarkUiTestHost.WithTheme(theme, () =>
            {
                foreach ((string ink, string surface, bool _) in s_pairs.Where(static pair => pair.Ink.StartsWith("Color_Text", StringComparison.Ordinal)))
                {
                    if (Read(ink) == Read(surface))
                        equal.Add($"{theme}: {ink} is the colour of {surface}");
                }
            });
        }

        Assert.AreEqual(0, equal.Count, string.Join(Environment.NewLine, equal));
    }

    private static Color Read(string key)
        => (Color)Application.Current.FindResource(key);

    // The WCAG 2 contrast ratio of two opaque colours, the same arithmetic as TombLib.WPF.Theming.ColorContrast (DarkUI.WPF.Tests does not reference TombLib).
    private static double Ratio(Color first, Color second)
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
