using System.IO;
using System.Windows.Media;
using DarkUI.WPF.Tests.Infrastructure;
using DarkUI.WPF.Theming;
using DarkUI.WPF.Theming.VsCode;

namespace DarkUI.WPF.Tests.Theming;

/// <summary>
/// The pane edges of a theme that comes from a file (round 3, F46): <c>Color_Border_Subtle</c> takes the border key of the theme or mixes the text colour into the sunken tone, and the
/// separators keep a contrast of 1.2:1 over the surface unless the theme is a high contrast one or sets the token itself.
/// </summary>
[TestClass]
public class PaneEdgeTests
{
    private const string Subtle = "Color_Border_Subtle";

    private static readonly Dictionary<string, Color> s_noOverrides = [];

    [TestMethod]
    public void ATheme_ThatSetsSideBarBorder_TakesItForThePaneEdge()
    {
        var definition = Resolve(VsCodeThemeKind.Dark, new Dictionary<string, Color>
        {
            ["sideBar.background"] = Rgb(0x16, 0x16, 0x1E),
            ["sideBar.border"] = Rgb(0x44, 0x44, 0x60)
        });

        Assert.AreEqual(Rgb(0x44, 0x44, 0x60), definition.Colors[Subtle]);
    }

    [TestMethod]
    public void ATheme_ThatSetsNoBorderKey_GetsTheTextColourMixedIntoTheSunkenTone()
    {
        var definition = Resolve(VsCodeThemeKind.Dark, new Dictionary<string, Color>
        {
            ["sideBar.background"] = Rgb(0x20, 0x20, 0x20),
            ["editor.foreground"] = Rgb(0xCC, 0xCC, 0xCC),
            ["foreground"] = Rgb(0xCC, 0xCC, 0xCC)
        });

        Color sunken = definition.Colors["Color_Surface_Sunken"];
        Color text = definition.Colors["Color_Text"];
        Color edge = definition.Colors[Subtle];

        Assert.AreNotEqual(sunken, edge, "the edge is not the pane fill");
        Assert.IsTrue(edge.R > sunken.R && edge.R < text.R, "it lies between the sunken tone and the text");
        Assert.AreEqual(TokenSource.Rule, definition.Sources[Subtle]);
    }

    [TestMethod]
    public void ABorderThatTheThemeDrawsAtTheSurface_IsMovedTowardTheTextUntilItIsSeen()
    {
        // Tokyo Night draws its pane borders at 1.06:1 on its surface.
        var definition = Resolve(VsCodeThemeKind.Dark, new Dictionary<string, Color>
        {
            ["sideBar.background"] = Rgb(0x16, 0x16, 0x1E),
            ["sideBar.border"] = Rgb(0x10, 0x10, 0x14),
            ["panel.border"] = Rgb(0x10, 0x10, 0x14),
            ["foreground"] = Rgb(0x78, 0x7C, 0x99)
        });

        foreach (string token in new[] { Subtle, "Color_Border" })
        {
            Color color = definition.Colors[token];

            Assert.AreEqual(255, color.A, token);
            Assert.IsTrue(Contrast(color, definition.Colors["Color_Surface"]) >= 1.2, token + " is seen: " + Contrast(color, definition.Colors["Color_Surface"]));
        }
    }

    [TestMethod]
    public void ABorderThatIsSeenAlready_KeepsItsColour()
    {
        var definition = Resolve(VsCodeThemeKind.Dark, new Dictionary<string, Color>
        {
            ["sideBar.background"] = Rgb(0x20, 0x20, 0x20),
            ["sideBar.border"] = Rgb(0x50, 0x50, 0x50)
        });

        Assert.AreEqual(Rgb(0x50, 0x50, 0x50), definition.Colors[Subtle]);
    }

    [TestMethod]
    public void ATransparentBorder_IsNotRaised_AndAnOverrideIsNotEither()
    {
        var transparent = Resolve(VsCodeThemeKind.Dark, new Dictionary<string, Color> { ["panel.border"] = Color.FromArgb(0, 0, 0, 0) });

        Assert.AreEqual(0, transparent.Colors["Color_Border"].A, "a theme that draws no border draws none");

        var overridden = ThemeResolver.Resolve(
            "Override",
            VsCodeThemeKind.Dark,
            new Dictionary<string, Color> { ["sideBar.background"] = Rgb(0x20, 0x20, 0x20) },
            new Dictionary<string, Color> { [Subtle] = Rgb(0x20, 0x20, 0x21) });

        Assert.AreEqual(Rgb(0x20, 0x20, 0x21), overridden.Colors[Subtle], "the darkui section is the author's word");
        Assert.AreEqual(TokenSource.Override, overridden.Sources[Subtle]);
    }

    [TestMethod]
    [DataRow(VsCodeThemeKind.HighContrastDark)]
    [DataRow(VsCodeThemeKind.HighContrastLight)]
    public void AHighContrastTheme_TakesTheDefaultBorderForThePaneEdge_AndIsNotRaised(VsCodeThemeKind kind)
    {
        var definition = Resolve(kind, s_noOverrides);

        Assert.AreEqual(definition.Colors["Color_Border"], definition.Colors[Subtle]);
    }

    [TestMethod]
    public void EveryBuiltInThemeSeparator_OfTheBundledThemes_KeepsItsContrast()
    {
        string folder = Path.Combine(RepoPaths.Root, "TombLib", "TombLib.Theming.Wpf", "Themes", "VSCode");

        foreach ((string file, VsCodeThemeKind kind) in new[] { ("dark_modern.json", VsCodeThemeKind.Dark), ("light_modern.json", VsCodeThemeKind.Light) })
        {
            string text = File.ReadAllText(Path.Combine(folder, file));
            var definition = ThemeResolver.Resolve(file, kind, DarkUiSectionReader.ReadWorkbenchColors(text), s_noOverrides);

            Assert.IsTrue(Contrast(definition.Colors[Subtle], definition.Colors["Color_Surface"]) >= 1.2 - 0.005, file + ": " + definition.Colors[Subtle]);
        }
    }

    private static ThemeDefinition Resolve(VsCodeThemeKind kind, IReadOnlyDictionary<string, Color> colors)
        => ThemeResolver.Resolve("Edges", kind, colors, s_noOverrides);

    private static Color Rgb(byte r, byte g, byte b)
        => Color.FromRgb(r, g, b);

    private static double Contrast(Color first, Color second)
    {
        double a = Luminance(first);
        double b = Luminance(second);

        return (Math.Max(a, b) + 0.05) / (Math.Min(a, b) + 0.05);
    }

    private static double Luminance(Color color)
        => (0.2126 * Channel(color.R)) + (0.7152 * Channel(color.G)) + (0.0722 * Channel(color.B));

    private static double Channel(byte value)
    {
        double s = value / 255.0;

        return s <= 0.03928 ? s / 12.92 : Math.Pow((s + 0.055) / 1.055, 2.4);
    }
}
