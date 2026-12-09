using DarkUI.WPF;
using DarkUI.WPF.Theming;
using Microsoft.Extensions.Logging.Abstractions;
using System.Globalization;
using System.Text;
using System.Windows.Media;

namespace TombLib.Theming.Wpf.Tests;

/// <summary>
/// The title bar of every theme is readable (round 5, F78): the text and the glyphs take the foreground that goes with the title bar background
/// (<c>titleBar.activeForeground</c> on <c>activeBackground</c>, the inactive pair on the inactive bar), and they stay readable on the fill of a hovered
/// and a pressed caption button or tool bar button. High Contrast Light drew the bar in its contrast border color (dark blue) and the text in
/// its own dark foreground, which no theme-level check of Color_Text against the surfaces can see.
/// </summary>
[TestClass]
public class TitleBarContrastTests
{
    private const double TextTarget = 4.5;
    private const double GlyphTarget = 3.0;

    private static readonly Color s_closeHover = Color.FromRgb(0xF0, 0x14, 0x28);
    private static readonly Color s_closePressed = Color.FromRgb(0x94, 0x0A, 0x14);

    [TestMethod]
    public void TheTitleBarText_AndGlyphs_AreReadableOnTheBar_InEveryBuiltInAndBundledTheme_ActiveAndInactive()
    {
        var failures = new List<string>();
        var table = new StringBuilder();

        foreach ((string name, ThemeDefinition definition) in Themes())
        {
            foreach (string state in new[] { string.Empty, "_Inactive" })
            {
                Color background = definition.Colors["Color_TitleBar_Background" + state];
                Color foreground = Over(definition.Colors["Color_TitleBar_Foreground" + state], background);
                double ratio = Ratio(foreground, background);

                table.AppendLine(string.Create(CultureInfo.InvariantCulture, $"{name,-34} bar{(state.Length == 0 ? " active  " : " inactive")} {foreground} on {background}: {ratio:0.00}:1"));

                // Text and glyphs share one foreground, so the text target (the higher one) holds for both.
                if (ratio < TextTarget)
                    failures.Add(string.Create(CultureInfo.InvariantCulture, $"{name}, bar{state}: {ratio:0.00}:1 ({foreground} on {background}), needs {TextTarget:0.0}:1 for text and {GlyphTarget:0.0}:1 for glyphs"));
            }
        }

        Console.WriteLine(table);
        Assert.AreEqual(0, failures.Count, string.Join(Environment.NewLine, failures));
    }

    [TestMethod]
    public void TheTitleBarForeground_IsReadableOnTheHoverAndPressFillsOfTheCaptionButtonsAndTheBarButtons()
    {
        var failures = new List<string>();
        var table = new StringBuilder();

        foreach ((string name, ThemeDefinition definition) in Themes())
        {
            foreach (string state in new[] { string.Empty, "_Inactive" })
            {
                string window = state.Length == 0 ? "active" : "inactive";
                Color bar = definition.Colors["Color_TitleBar_Background" + state];
                Color foreground = Over(definition.Colors["Color_TitleBar_Foreground" + state], bar);

                // The caption buttons draw glyphs (3:1) on the button overlays, and the buttons of a title bar content (TombIDE) draw text (4.5:1) on the tool bar overlays.
                (string Fill, string Token, double Target)[] fills =
                [
                    ("caption hover", "Color_Button_Overlay_Hover", GlyphTarget),
                    ("caption pressed", "Color_Button_Overlay_Pressed", GlyphTarget),
                    ("bar button hover", "Color_Toolbar_Overlay_Hover", TextTarget),
                    ("bar button pressed", "Color_Toolbar_Overlay_Pressed", TextTarget)
                ];

                foreach ((string fill, string token, double target) in fills)
                {
                    Color face = Over(definition.Colors[token], bar);
                    Color ink = Over(foreground, face);
                    double ratio = Ratio(ink, face);

                    table.AppendLine(string.Create(CultureInfo.InvariantCulture, $"{name,-34} {window,-8} {fill,-18} {ink} on {face}: {ratio:0.00}:1"));

                    if (ratio < target)
                        failures.Add(string.Create(CultureInfo.InvariantCulture, $"{name}, {window} {fill}: {ratio:0.00}:1 ({ink} on {face}), needs {target:0.0}:1"));
                }
            }
        }

        // The close button is red in every theme, and its glyph is white on it.
        foreach ((string fill, Color face) in new[] { ("close hover", s_closeHover), ("close pressed", s_closePressed) })
        {
            double ratio = Ratio(Colors.White, face);

            table.AppendLine(string.Create(CultureInfo.InvariantCulture, $"{"every theme",-34} {fill,-18} #FFFFFF on {face}: {ratio:0.00}:1"));

            if (ratio < GlyphTarget)
                failures.Add(string.Create(CultureInfo.InvariantCulture, $"{fill}: {ratio:0.00}:1, needs {GlyphTarget:0.0}:1"));
        }

        Console.WriteLine(table);
        Assert.AreEqual(0, failures.Count, string.Join(Environment.NewLine, failures));
    }

    private static List<(string Name, ThemeDefinition Definition)> Themes()
    {
        var themes = new List<(string, ThemeDefinition)>
        {
            ("Dark", ThemeDefinition.FromBuiltIn(Theme.Dark)),
            ("Light", ThemeDefinition.FromBuiltIn(Theme.Light)),
            ("Black", ThemeDefinition.FromBuiltIn(Theme.Black)),
            ("Classic", ThemeDefinition.FromBuiltIn(Theme.WinRoomEdit))
        };

        LoadedTheme original = ThemeLoad.ReadBuiltIn(BuiltInThemes.DarkOriginal, NullLogger.Instance) ?? throw new AssertFailedException("Dark (Original) cannot be read.");

        themes.Add(("Dark (Original)", ThemeLoad.Resolve("Dark (Original)", original)));

        foreach (ThemeCatalogEntry entry in new ThemeFileLoader().ReadBundled(AppThemeOptions.DefaultBundledFolder).Entries)
            themes.Add((entry.Id, ThemeLoad.Resolve(entry.Label, entry.Loaded.Required())));

        Assert.IsTrue(themes.Any(static theme => theme.Item1 == "vscode.light-high-contrast"), "High Contrast Light is in the list.");
        Assert.IsTrue(themes.Any(static theme => theme.Item1 == "vscode.dark-high-contrast"), "High Contrast Dark is in the list.");

        return themes;
    }

    // A translucent color drawn over an opaque one.
    private static Color Over(Color top, Color below)
    {
        double alpha = top.A / 255.0;

        return Color.FromRgb(
            (byte)Math.Round((top.R * alpha) + (below.R * (1.0 - alpha))),
            (byte)Math.Round((top.G * alpha) + (below.G * (1.0 - alpha))),
            (byte)Math.Round((top.B * alpha) + (below.B * (1.0 - alpha))));
    }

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
