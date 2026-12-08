using DarkUI.WPF.Theming;
using System.Windows.Media;

namespace TombLib.Theming.Wpf.Tests;

/// <summary>
/// Every theme that the tools ship (the DarkUI themes and the bundled files, among them One Dark Pro and Tokyo Night) draws a combo box, a text
/// box, a number box, a check box and a button that can be seen on the surfaces where they sit: the window background and the sunken and header
/// backgrounds of a panel or a group. The edge or the fill of each control is at least 1.5:1 to the surface (owner item F79, where the combo
/// boxes of One Dark Pro had no border and a fill that is the color of the window).
/// </summary>
[TestClass]
public class ControlEdgeVisibilityTests
{
    private const double MinimumRatio = 1.5;

    private static readonly string[] s_surfaces = ["Color_Surface", "Color_Surface_Header", "Color_Surface_Sunken"];

    private static readonly ControlParts[] s_controls =
    [
        new("combo box", "Color_Control_Background", "Color_Dropdown_Border"),
        new("text box", "Color_Input_Background", "Color_Input_Border"),
        new("number box", "Color_Control_Background", "Color_Input_Border"),
        new("check box", "Color_CheckBox_Background", "Color_CheckBox_Border"),
        new("button", "Color_Button_Background", "Color_Button_Border")
    ];

    [TestMethod]
    public void EveryTheme_GivesEachControlAVisibleEdgeOrFill()
    {
        var failures = new List<string>();

        foreach ((string themeName, ThemeDefinition definition) in LoadAllThemes())
        {
            foreach (ControlParts control in s_controls)
            {
                foreach (string surfaceName in s_surfaces)
                {
                    Color surface = definition.Colors[surfaceName];
                    Color edge = Over(definition.Colors[control.Edge], surface);
                    Color fill = Over(definition.Colors[control.Fill], surface);
                    double edgeRatio = Contrast(edge, surface);
                    double fillRatio = Contrast(fill, surface);

                    if (edgeRatio >= MinimumRatio || fillRatio >= MinimumRatio)
                        continue;

                    // An edge that the theme gave on purpose is the theme's look: a darkui override, the built-in table, or a VS Code key of a color other
                    // than the control's own (the TombIDE themes keep the soft edge of Dark, 1.3:1 to 1.4:1). A border of the color of the control is VS Code's
                    // way to say "no border", and then the fill has to show the control.
                    TokenSource source = definition.Sources[control.Edge];
                    bool onPurpose = source is TokenSource.Override or TokenSource.BuiltIn || (source is TokenSource.ThemeKey && edge != fill);

                    if (!onPurpose)
                        failures.Add($"{themeName}: {control.Name} on {surfaceName}: edge {edgeRatio:0.00}:1, fill {fillRatio:0.00}:1 ({control.Edge} from {source})");
                }
            }
        }

        Assert.AreEqual(0, failures.Count, string.Join(Environment.NewLine, failures));
    }

    [TestMethod]
    public void TheSweep_CoversTheDarkUiThemesAndEveryBundledTheme_OneDarkProAndTokyoNightAmongThem()
    {
        string[] names = [.. LoadAllThemes().Select(static theme => theme.Name)];

        Assert.IsTrue(names.Length >= BuiltInThemes.All.Count + 17, "the DarkUI themes and the bundled themes: " + names.Length);
        CollectionAssert.IsSubsetOf(new[] { "DarkUI Dark", "DarkUI Light", "One Dark Pro", "Tokyo Night" }, names);
    }

    [TestMethod]
    public void OneDarkPro_ComboBoxIsNotTheColorOfItsSurface()
    {
        // Owner item F79: dropdown.border, dropdown.background and sideBar.background of One Dark Pro are one color.
        ThemeDefinition definition = LoadAllThemes().Single(static theme => theme.Name == "One Dark Pro").Definition;

        Assert.AreNotEqual(definition.Colors["Color_Surface"], definition.Colors["Color_Dropdown_Border"]);
        Assert.IsTrue(Contrast(definition.Colors["Color_Dropdown_Border"], definition.Colors["Color_Surface"]) >= MinimumRatio);
    }

    private static IEnumerable<(string Name, ThemeDefinition Definition)> LoadAllThemes()
    {
        foreach (BuiltInTheme theme in BuiltInThemes.All)
            yield return ("DarkUI " + theme.Name, theme.GetDefinition());

        var bundled = new ThemeFileLoader().ReadBundled(AppThemeOptions.DefaultBundledFolder);

        Assert.AreEqual(0, bundled.Issues.Count, string.Join(Environment.NewLine, bundled.Issues));

        foreach (ThemeCatalogEntry entry in bundled.Entries)
            yield return (entry.Label, ThemeLoad.Resolve(entry.Label, entry.Loaded.Required()));
    }

    private static Color Over(Color color, Color below)
    {
        double alpha = color.A / 255.0;

        return Color.FromRgb(Mix(color.R, below.R, alpha), Mix(color.G, below.G, alpha), Mix(color.B, below.B, alpha));
    }

    private static byte Mix(byte top, byte bottom, double alpha)
        => (byte)Math.Round((top * alpha) + (bottom * (1.0 - alpha)), MidpointRounding.AwayFromZero);

    private static double Contrast(Color first, Color second)
    {
        double a = Luminance(first);
        double b = Luminance(second);

        return (Math.Max(a, b) + 0.05) / (Math.Min(a, b) + 0.05);
    }

    private static double Luminance(Color color)
        => (0.2126 * Linear(color.R)) + (0.7152 * Linear(color.G)) + (0.0722 * Linear(color.B));

    private static double Linear(byte channel)
    {
        double value = channel / 255.0;

        return value <= 0.03928 ? value / 12.92 : Math.Pow((value + 0.055) / 1.055, 2.4);
    }

    private sealed record ControlParts(string Name, string Fill, string Edge);
}
