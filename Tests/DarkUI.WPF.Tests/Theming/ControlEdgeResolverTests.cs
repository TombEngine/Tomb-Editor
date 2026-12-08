using System.IO;
using System.Windows.Media;
using DarkUI.WPF.Tests.Infrastructure;
using DarkUI.WPF.Theming;
using DarkUI.WPF.Theming.VsCode;

namespace DarkUI.WPF.Tests.Theming;

/// <summary>
/// The edges of the controls that a theme leaves out or hides (owner item F79). One Dark Pro sets <c>dropdown.border</c> to the color of
/// <c>dropdown.background</c>, which is the color of <c>sideBar.background</c> too, so its combo boxes had no edge and no fill to be seen by. A
/// defaulted or derived border takes <c>input.border</c> or an edge derived from the surface; a border that the theme sets on purpose stays.
/// </summary>
[TestClass]
public class ControlEdgeResolverTests
{
    private const double VisibleRatio = 1.5;

    private static readonly string[] s_surfaces = ["Color_Surface", "Color_Surface_Header", "Color_Surface_Sunken"];

    [TestMethod]
    public void OneDarkPro_ComboBoxHasAVisibleEdge()
    {
        var definition = ResolveFile("OneDarkPro", "OneDark-Pro.json", VsCodeThemeKind.Dark);

        AssertVisibleOnEverySurface(definition, "Color_Dropdown_Border");
        Assert.AreNotEqual(definition.Colors["Color_Control_Background"], definition.Colors["Color_Dropdown_Border"], "the edge is not the color of the fill");
    }

    [TestMethod]
    public void OneDarkPro_EveryControlEdgeIsVisible()
    {
        var definition = ResolveFile("OneDarkPro", "OneDark-Pro.json", VsCodeThemeKind.Dark);

        foreach (string token in new[] { "Color_Dropdown_Border", "Color_Input_Border", "Color_Button_Border", "Color_CheckBox_Border" })
            AssertVisibleOnEverySurface(definition, token);
    }

    [TestMethod]
    public void ABorderThatTheThemeLeavesOut_TakesTheInputBorder_WhenThatIsVisible()
    {
        // The dark default of dropdown.border is the color of dropdown.background; the input border is set and visible.
        var definition = Resolve(
            VsCodeThemeKind.Dark,
            ("sideBar.background", "#21252B"),
            ("dropdown.background", "#21252B"),
            ("input.border", "#5A6270"));

        Assert.AreEqual(TokenSource.VsCodeDefault, definition.Sources["Color_Dropdown_Border"]);
        Assert.AreEqual(definition.Colors["Color_Input_Border"], definition.Colors["Color_Dropdown_Border"]);
        AssertVisibleOnEverySurface(definition, "Color_Dropdown_Border");
    }

    [TestMethod]
    public void ABorderThatTheThemeLeavesOut_GetsASubtleEdgeOfTheSurface()
    {
        // Whichever way it is found (the input border or an edge mixed from the surface toward the text), the edge is a clear line, not the text color.
        var definition = Resolve(
            VsCodeThemeKind.Dark,
            ("sideBar.background", "#21252B"),
            ("dropdown.background", "#21252B"),
            ("editor.foreground", "#ABB2BF"));

        Color surface = definition.Colors["Color_Surface"];
        Color edge = definition.Colors["Color_Dropdown_Border"];

        AssertVisibleOnEverySurface(definition, "Color_Dropdown_Border");
        Assert.IsTrue(WcagContrast.Ratio(edge, surface) < 2.2, "the edge is subtle, not the text color");
        Assert.IsTrue(ContrastToBlack(edge) > ContrastToBlack(surface), "a dark theme mixes the edge toward its light text");
    }

    [TestMethod]
    public void ALightTheme_DerivesTheEdgeTowardItsDarkText()
    {
        var definition = Resolve(
            VsCodeThemeKind.Light,
            ("sideBar.background", "#F3F3F3"),
            ("dropdown.background", "#F3F3F3"),
            ("dropdown.border", "#F3F3F3"),
            ("button.secondaryBackground", "#F3F3F3"),
            ("foreground", "#3B3B3B"));

        AssertVisibleOnEverySurface(definition, "Color_Dropdown_Border");
        AssertVisibleOnEverySurface(definition, "Color_Button_Border");
        Assert.IsTrue(ContrastToBlack(definition.Colors["Color_Dropdown_Border"]) < ContrastToBlack(definition.Colors["Color_Surface"]));
    }

    [TestMethod]
    public void ABorderThatTheThemeSetsOnPurpose_Stays()
    {
        // A color of its own, even a faint one (1.24:1 to the window): the theme chose it. dropdown.border is not the color of the fill, so it is an edge,
        // not "no border", and it is not hidden.
        var definition = Resolve(
            VsCodeThemeKind.Dark,
            ("sideBar.background", "#21252B"),
            ("dropdown.background", "#21252B"),
            ("dropdown.border", "#2F343D"),
            ("button.secondaryBorder", "#2F343D"));

        Assert.AreEqual(Color.FromRgb(0x2F, 0x34, 0x3D), definition.Colors["Color_Dropdown_Border"]);
        Assert.AreEqual(TokenSource.ThemeKey, definition.Sources["Color_Dropdown_Border"]);
        Assert.AreEqual(Color.FromRgb(0x2F, 0x34, 0x3D), definition.Colors["Color_Button_Border"]);
    }

    [TestMethod]
    public void AThemeKeyThatIsHiddenOnEverySurface_OverAFillThatIsHiddenToo_IsReplaced()
    {
        // Ayu Light: dropdown.border is #6B7D8F at alpha 0x1F, about 1.15:1 to the window, over a fill that is the color of the window (the panel
        // backgrounds are set too, so that no surface shows the fill).
        var definition = Resolve(
            VsCodeThemeKind.Light,
            ("sideBar.background", "#FCFCFC"),
            ("sideBarSectionHeader.background", "#FCFCFC"),
            ("editorGroupHeader.tabsBackground", "#FCFCFC"),
            ("dropdown.background", "#FCFCFC"),
            ("dropdown.border", "#6B7D8F1F"),
            ("foreground", "#5C6166"));

        Assert.AreEqual(TokenSource.ThemeKey, definition.Sources["Color_Dropdown_Border"]);
        AssertVisibleOnEverySurface(definition, "Color_Dropdown_Border");
    }

    [TestMethod]
    public void AFaintThemeKey_OverAFillThatShows_Stays()
    {
        // The same faint edge, but the fill is a clear 1.5:1 or more to the surface: the control is there.
        var colors = ColorsOf(("sideBar.background", "#FCFCFC"), ("dropdown.background", "#DADADA"), ("dropdown.border", "#6B7D8F1F"), ("foreground", "#5C6166"));
        var definition = ThemeResolver.Resolve("Test", VsCodeThemeKind.Light, colors, new Dictionary<string, Color>());

        Assert.AreEqual(Color.FromArgb(0x1F, 0x6B, 0x7D, 0x8F), definition.Colors["Color_Dropdown_Border"]);
    }

    [TestMethod]
    public void ADefaultedBorderThatIsTheColorOfAFillThatShows_Stays()
    {
        // The dark default of dropdown.border is dropdown.background. A visible fill needs no edge, as in VS Code.
        var definition = Resolve(
            VsCodeThemeKind.Dark,
            ("sideBar.background", "#21252B"),
            ("dropdown.background", "#4A5160"));

        Assert.AreEqual(TokenSource.VsCodeDefault, definition.Sources["Color_Dropdown_Border"]);
        Assert.AreEqual(Color.FromRgb(0x4A, 0x51, 0x60), definition.Colors["Color_Dropdown_Border"]);
    }

    [TestMethod]
    public void AnInputBorderThatIsTheColorOfAFillThatIsHidden_IsReplaced()
    {
        // The minimum contrast of the input moves the border away from the surface first; the border is still judged as the theme gave it.
        var definition = Resolve(
            VsCodeThemeKind.Dark,
            ("sideBar.background", "#14141B"),
            ("input.background", "#14141B"),
            ("input.border", "#14141B"));

        AssertVisibleOnEverySurface(definition, "Color_Input_Border");
    }

    [TestMethod]
    public void WhenTheTextColorCannotReachTheRatio_TheBorderIsLeftAsItWas()
    {
        // Text of the color of the surface: no mix reaches 1.6:1, so there is nothing to derive and the given border stays.
        var definition = Resolve(
            VsCodeThemeKind.Dark,
            ("sideBar.background", "#21252B"),
            ("dropdown.background", "#21252B"),
            ("foreground", "#21252B"),
            ("editor.foreground", "#21252B"));

        Assert.AreEqual(Color.FromRgb(0x21, 0x25, 0x2B), definition.Colors["Color_Dropdown_Border"]);
    }

    [TestMethod]
    public void ABorderlessLook_WhoseFillCanBeSeen_Stays()
    {
        // dropdown.border is the color of dropdown.background, and the fill is lighter than every surface: a look without an edge, as the theme meant it.
        var definition = Resolve(
            VsCodeThemeKind.Dark,
            ("sideBar.background", "#21252B"),
            ("dropdown.background", "#4A5160"),
            ("dropdown.border", "#4A5160"));

        Assert.AreEqual(Color.FromRgb(0x4A, 0x51, 0x60), definition.Colors["Color_Dropdown_Border"]);
    }

    [TestMethod]
    public void ADarkUiOverride_AlwaysStays()
    {
        var colors = ColorsOf(("sideBar.background", "#21252B"), ("dropdown.background", "#21252B"));
        var overrides = new Dictionary<string, Color> { ["Color_Dropdown_Border"] = Color.FromRgb(0x21, 0x25, 0x2B) };

        var definition = ThemeResolver.Resolve("Test", VsCodeThemeKind.Dark, colors, overrides);

        Assert.AreEqual(Color.FromRgb(0x21, 0x25, 0x2B), definition.Colors["Color_Dropdown_Border"]);
        Assert.AreEqual(TokenSource.Override, definition.Sources["Color_Dropdown_Border"]);
    }

    [TestMethod]
    public void ABorderThatIsVisibleAlready_IsNotTouched()
    {
        // A clear edge of the theme: nothing is changed that already works.
        var definition = Resolve(
            VsCodeThemeKind.Dark,
            ("sideBar.background", "#1F1F1F"),
            ("dropdown.background", "#313131"),
            ("dropdown.border", "#8C8C8C"));

        Assert.AreEqual(Color.FromRgb(0x8C, 0x8C, 0x8C), definition.Colors["Color_Dropdown_Border"]);
    }

    private static ThemeDefinition ResolveFile(string folder, string fileName, VsCodeThemeKind kind)
    {
        string path = Path.Combine(RepoPaths.Root, "TombLib", "TombLib.Theming.Wpf", "Themes", folder, fileName);
        string text = File.ReadAllText(path);

        return ThemeResolver.Resolve(fileName, kind, DarkUiSectionReader.ReadWorkbenchColors(text), DarkUiSectionReader.Read(text));
    }

    private static ThemeDefinition Resolve(VsCodeThemeKind kind, params (string Key, string Color)[] colors)
        => ThemeResolver.Resolve("Test", kind, ColorsOf(colors), new Dictionary<string, Color>());

    private static Dictionary<string, Color> ColorsOf(params (string Key, string Color)[] colors)
        => colors.ToDictionary(static pair => pair.Key, static pair => ParseVsCode(pair.Color), StringComparer.Ordinal);

    // A color of a theme file: #RRGGBB or #RRGGBBAA.
    private static Color ParseVsCode(string text)
        => text.Length == 9
            ? Color.FromArgb(Convert.ToByte(text[7..9], 16), Convert.ToByte(text[1..3], 16), Convert.ToByte(text[3..5], 16), Convert.ToByte(text[5..7], 16))
            : Color.FromRgb(Convert.ToByte(text[1..3], 16), Convert.ToByte(text[3..5], 16), Convert.ToByte(text[5..7], 16));

    private static void AssertVisibleOnEverySurface(ThemeDefinition definition, string token)
    {
        foreach (string surfaceName in s_surfaces)
        {
            Color surface = definition.Colors[surfaceName];
            double ratio = WcagContrast.Ratio(ThemeResolver.ComposeOver(definition.Colors[token], surface), surface);

            Assert.IsTrue(ratio >= VisibleRatio, $"{token} is {ratio:0.00}:1 to {surfaceName}, less than {VisibleRatio}:1.");
        }
    }

    private static double ContrastToBlack(Color color)
        => WcagContrast.Ratio(color, Colors.Black);
}
