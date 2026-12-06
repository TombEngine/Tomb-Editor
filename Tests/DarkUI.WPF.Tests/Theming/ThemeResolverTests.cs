using System.IO;
using System.Text.Json;
using System.Windows.Media;
using DarkUI.WPF.Tests.Infrastructure;
using DarkUI.WPF.Theming;
using DarkUI.WPF.Theming.VsCode;

namespace DarkUI.WPF.Tests.Theming;

/// <summary>
/// The theme resolver (rework step R4, review 1 S2 and S3) gives every token a colour: a sparse theme resolves in VS Code's key space without the
/// base theme, an override of a mapped token reaches the keys that depend on it, a DarkUI-only override reaches the rules that read it, and
/// surfaces are composed while the other kinds keep their alpha.
/// </summary>
[TestClass]
public class ThemeResolverTests
{
    private static readonly Dictionary<string, Color> s_noColors = [];

    private static readonly string[] s_bundledThemes =
    [
        "dark_modern.json",
        "light_modern.json",
        "hc_black.json",
        "hc_light.json"
    ];

    [TestMethod]
    [DataRow(VsCodeThemeKind.Dark)]
    [DataRow(VsCodeThemeKind.Light)]
    [DataRow(VsCodeThemeKind.HighContrastDark)]
    [DataRow(VsCodeThemeKind.HighContrastLight)]
    public void AnEmptyTheme_ResolvesEveryTokenWithoutTheBaseTheme(VsCodeThemeKind kind)
    {
        var definition = ThemeResolver.Resolve("Empty", kind, s_noColors, s_noColors);

        AssertComplete(definition);
        CollectionAssert.AreEqual(Array.Empty<string>(), definition.BaseThemeTokens.ToArray(), "Tokens that reached the base theme.");
        Assert.AreEqual(0, definition.Issues.Count);
    }

    [TestMethod]
    public void TheOverrideOfOneToken_DoesNotMoveAnotherTokenOfTheSameVsCodeKeyFamily()
    {
        var red = Color.FromRgb(0xFF, 0x00, 0x00);
        var grey = Color.FromRgb(0x98, 0x98, 0x98);
        var white = Color.FromRgb(0xFF, 0xFF, 0xFF);

        // Review 3, S1: Color_Control_Background and Color_ComboBox_Background used to share dropdown.background, so the later token won for both.
        var combo = ThemeResolver.Resolve("Combo", VsCodeThemeKind.Dark, s_noColors, new Dictionary<string, Color> { ["Color_ComboBox_Background"] = red });

        Assert.AreEqual(red, combo.Colors["Color_ComboBox_Background"]);
        Assert.AreNotEqual(red, combo.Colors["Color_Control_Background"]);

        var both = ThemeResolver.Resolve(
            "Both",
            VsCodeThemeKind.Light,
            s_noColors,
            new Dictionary<string, Color> { ["Color_Control_Background"] = grey, ["Color_ComboBox_Background"] = white });

        Assert.AreEqual(grey, both.Colors["Color_Control_Background"]);
        Assert.AreEqual(white, both.Colors["Color_ComboBox_Background"]);
        Assert.AreEqual(TokenSource.Override, both.Sources["Color_Control_Background"]);
        Assert.AreEqual(TokenSource.Override, both.Sources["Color_ComboBox_Background"]);
    }

    [TestMethod]
    public void AnEmptyDarkTheme_TakesVsCodesOwnDefaults()
    {
        var definition = ThemeResolver.Resolve("Empty", VsCodeThemeKind.Dark, s_noColors, s_noColors);

        // sideBar.background and foreground of VS Code's dark defaults.
        Assert.AreEqual(Color.FromRgb(0x25, 0x25, 0x26), definition.Colors["Color_Surface"]);
        Assert.AreEqual(Color.FromRgb(0xCC, 0xCC, 0xCC), definition.Colors["Color_Text"]);
        Assert.AreEqual(TokenSource.VsCodeDefault, definition.Sources["Color_Surface"]);
    }

    [TestMethod]
    public void ATokenTakesTheFirstKeyOfItsChainThatTheThemeDefines()
    {
        // Color_Surface maps to sideBar.background, panel.background, editor.background: only the last two are defined.
        var colors = new Dictionary<string, Color>
        {
            ["panel.background"] = Color.FromRgb(0x10, 0x20, 0x30),
            ["editor.background"] = Color.FromRgb(0x40, 0x50, 0x60)
        };

        var definition = ThemeResolver.Resolve("Chain", VsCodeThemeKind.Dark, colors, s_noColors);

        Assert.AreEqual(Color.FromRgb(0x10, 0x20, 0x30), definition.Colors["Color_Surface"]);
        Assert.AreEqual(TokenSource.ThemeKey, definition.Sources["Color_Surface"]);
    }

    [TestMethod]
    public void AnOverrideOfAMappedToken_ReachesTheVsCodeKeysThatDependOnIt()
    {
        // Color_Selection maps to list.activeSelectionBackground, and menu.selectionBackground defaults to that key,
        // which Color_Menu_Overlay_Hover maps to. Without the write-back the menu would keep VS Code's own blue.
        var red = Color.FromRgb(0xFF, 0x00, 0x00);
        var overrides = new Dictionary<string, Color> { ["Color_Selection"] = red };

        var definition = ThemeResolver.Resolve("Override", VsCodeThemeKind.Dark, s_noColors, overrides);

        Assert.AreEqual(red, definition.Colors["Color_Selection"]);
        Assert.AreEqual(TokenSource.Override, definition.Sources["Color_Selection"]);
        Assert.AreEqual(red, definition.Colors["Color_Menu_Overlay_Hover"]);
        Assert.AreEqual(TokenSource.VsCodeDefault, definition.Sources["Color_Menu_Overlay_Hover"]);
    }

    [TestMethod]
    public void AnOverrideWinsOverAKeyThatTheThemeDefines()
    {
        var colors = new Dictionary<string, Color> { ["list.activeSelectionBackground"] = Color.FromRgb(0x00, 0xFF, 0x00) };
        var overrides = new Dictionary<string, Color> { ["Color_Selection"] = Color.FromRgb(0x00, 0x00, 0xFF) };

        var definition = ThemeResolver.Resolve("Override", VsCodeThemeKind.Dark, colors, overrides);

        Assert.AreEqual(Color.FromRgb(0x00, 0x00, 0xFF), definition.Colors["Color_Selection"]);
        Assert.AreEqual(Color.FromRgb(0x00, 0x00, 0xFF), definition.Colors["Color_Menu_Overlay_Hover"]);
    }

    [TestMethod]
    public void AnOverrideOfADarkUiOnlyToken_ReachesTheRulesThatReadIt()
    {
        // Color_Overlay_Checked has no VS Code key; Color_Overlay_CheckedHover reads it. Color_Overlay_Hover is read by the opaque legacy twin.
        var checkedColor = Color.FromArgb(0x55, 0x12, 0x34, 0x56);
        var hover = Color.FromArgb(0x40, 0x65, 0x43, 0x21);
        var overrides = new Dictionary<string, Color> { ["Color_Overlay_Checked"] = checkedColor, ["Color_Overlay_Hover"] = hover };

        var definition = ThemeResolver.Resolve("Only", VsCodeThemeKind.Dark, s_noColors, overrides);

        Assert.AreEqual(checkedColor, definition.Colors["Color_Overlay_Checked"]);
        Assert.AreEqual(checkedColor, definition.Colors["Color_Overlay_CheckedHover"]);
        Assert.AreEqual(Color.FromRgb(0x65, 0x43, 0x21), definition.Colors["Legacy_Overlay_Hover_Opaque"]);
        Assert.AreEqual(TokenSource.Rule, definition.Sources["Color_Overlay_CheckedHover"]);
    }

    [TestMethod]
    public void ARuleReadsTheResolvedTokensOfTheTheme()
    {
        // Color_Surface_Raised = mix(@Color_Surface, @Color_Text, 0.25): black and white give 63.75, which the RGBA constructor of VS Code truncates to 0x3F.
        var colors = new Dictionary<string, Color>
        {
            ["sideBar.background"] = Color.FromRgb(0, 0, 0),
            ["foreground"] = Color.FromRgb(255, 255, 255)
        };

        var definition = ThemeResolver.Resolve("Rule", VsCodeThemeKind.Dark, colors, s_noColors);

        Assert.AreEqual(Color.FromRgb(0x3F, 0x3F, 0x3F), definition.Colors["Color_Surface_Raised"]);
    }

    [TestMethod]
    public void ARootSurfaceWithAlpha_IsComposedOverTheBaseThemesValue_AndDependantsOverIt()
    {
        // 50 percent black (0x80) over the built-in Dark #3C3F41 gives (30, 31, 32).
        var colors = new Dictionary<string, Color> { ["sideBar.background"] = Color.FromArgb(0x80, 0, 0, 0) };

        var definition = ThemeResolver.Resolve("Alpha", VsCodeThemeKind.Dark, colors, s_noColors);

        Assert.AreEqual(Color.FromRgb(30, 31, 32), definition.Colors["Color_Surface"]);

        // sideBarSectionHeader.background defaults to transparent(#808080, 0.2): its parent is the composed surface, so it gives (50, 50, 51).
        Assert.AreEqual(Color.FromRgb(50, 50, 51), definition.Colors["Color_Surface_Header"]);
    }

    [TestMethod]
    public void ASurfaceOverrideWithAlpha_IsComposedOverItsParent()
    {
        // 50 percent white over the opaque parent (0, 0, 0): the parent is Color_Surface, set to black.
        var colors = new Dictionary<string, Color> { ["sideBar.background"] = Color.FromRgb(0, 0, 0) };
        var overrides = new Dictionary<string, Color> { ["Color_Control_Background_Disabled"] = Color.FromArgb(0x80, 255, 255, 255) };

        var definition = ThemeResolver.Resolve("Alpha", VsCodeThemeKind.Dark, colors, overrides);

        Assert.AreEqual(Color.FromRgb(128, 128, 128), definition.Colors["Color_Control_Background_Disabled"]);
        Assert.AreEqual(255, definition.Colors["Color_Control_Background_Disabled"].A);
    }

    [TestMethod]
    public void OverlayBorderTextAndShadowTokens_KeepTheirAlpha()
    {
        var overlay = Color.FromArgb(0x40, 0xFF, 0xFF, 0xFF);
        var colors = new Dictionary<string, Color>
        {
            ["button.secondaryHoverBackground"] = overlay,
            ["panel.border"] = Color.FromArgb(0x59, 0x80, 0x80, 0x80),
            ["foreground"] = Color.FromArgb(0xCC, 0xAA, 0xBB, 0xCC),
            ["widget.shadow"] = Color.FromArgb(0x20, 0, 0, 0)
        };

        var definition = ThemeResolver.Resolve("Keep", VsCodeThemeKind.Dark, colors, s_noColors);

        Assert.AreEqual(overlay, definition.Colors["Color_Button_Overlay_Hover"]);
        Assert.AreEqual(Color.FromArgb(0x59, 0x80, 0x80, 0x80), definition.Colors["Color_Border"]);
        Assert.AreEqual(Color.FromArgb(0xCC, 0xAA, 0xBB, 0xCC), definition.Colors["Color_Text"]);
        Assert.AreEqual(Color.FromArgb(0x20, 0, 0, 0), definition.Colors["Color_Shadow"]);
    }

    [TestMethod]
    public void NoSurfaceHasAlpha_InAnyResolvedTheme()
    {
        var table = TokenTable.Instance;
        var colors = new Dictionary<string, Color>
        {
            ["sideBar.background"] = Color.FromArgb(0x10, 1, 2, 3),
            ["editor.background"] = Color.FromArgb(0x20, 4, 5, 6),
            ["menu.background"] = Color.FromArgb(0x30, 7, 8, 9)
        };

        foreach (var kind in Enum.GetValues<VsCodeThemeKind>())
        {
            var definition = ThemeResolver.Resolve("Alpha", kind, colors, s_noColors);

            foreach (var token in table.Tokens.Where(static token => token.Kind == TokenKind.Surface))
                Assert.AreEqual(255, definition.Colors[token.Name].A, $"{kind}: {token.Name}");
        }
    }

    [TestMethod]
    public void TheIssuesOfTheSection_AreCarriedIntoTheDefinition()
    {
        var section = DarkUiSectionReader.Read("""{ "darkui": { "Color_Nope": "#FFFFFF", "Color_Focus": "pink", "Color_Accent": "#00FF00" } }""");

        var definition = ThemeResolver.Resolve("Issues", VsCodeThemeKind.Dark, s_noColors, section);

        Assert.AreEqual(2, definition.Issues.Count);
        Assert.IsTrue(definition.Issues.Any(static issue => issue.Kind == ThemeIssueKind.UnknownToken && issue.Subject == "Color_Nope"));
        Assert.IsTrue(definition.Issues.Any(static issue => issue.Kind == ThemeIssueKind.InvalidColor && issue.Subject == "Color_Focus"));
        Assert.AreEqual(Color.FromRgb(0, 0xFF, 0), definition.Colors["Color_Accent"]);
    }

    [TestMethod]
    public void TheBaseThemeOfAKind_IsDarkLightOrBlack()
    {
        Assert.AreEqual(Theme.Dark, ThemeResolver.GetBaseTheme(VsCodeThemeKind.Dark));
        Assert.AreEqual(Theme.Light, ThemeResolver.GetBaseTheme(VsCodeThemeKind.Light));
        Assert.AreEqual(Theme.Black, ThemeResolver.GetBaseTheme(VsCodeThemeKind.HighContrastDark));
        Assert.AreEqual(Theme.Light, ThemeResolver.GetBaseTheme(VsCodeThemeKind.HighContrastLight));
    }

    [TestMethod]
    [DataRow("VSCode/dark_modern.json", VsCodeThemeKind.Dark)]
    [DataRow("VSCode/light_modern.json", VsCodeThemeKind.Light)]
    [DataRow("VSCode/hc_black.json", VsCodeThemeKind.HighContrastDark)]
    [DataRow("VSCode/hc_light.json", VsCodeThemeKind.HighContrastLight)]
    [DataRow("TokyoNight/tokyo-night-color-theme.json", VsCodeThemeKind.Dark)]
    [DataRow("TombIDE/obsidian-color-theme.json", VsCodeThemeKind.Dark)]
    public void ABundledVsCodeTheme_ResolvesCompletely(string file, VsCodeThemeKind kind)
    {
        string path = Path.Combine(RepoPaths.Root, "TombLib", "TombLib.Scripting.Wpf", "Themes", file);
        var colors = ReadWorkbenchColors(path);

        var definition = ThemeResolver.Resolve(Path.GetFileNameWithoutExtension(path), kind, colors, DarkUiSectionReader.Read(File.ReadAllText(path)));

        Assert.IsTrue(colors.Count > 0, "The theme file defines no colour.");
        AssertComplete(definition);
        Assert.AreEqual(0, definition.Issues.Count);
    }

    private static void AssertComplete(ThemeDefinition definition)
    {
        var table = TokenTable.Instance;

        foreach (var token in table.Tokens)
            Assert.IsTrue(definition.Colors.ContainsKey(token.Name), $"{token.Name} has no colour.");

        foreach (var token in table.LegacyTokens)
            Assert.IsTrue(definition.Colors.ContainsKey(token.Name), $"{token.Name} has no colour.");

        Assert.AreEqual(table.Tokens.Count + table.LegacyTokens.Count, definition.Colors.Count);
        Assert.AreEqual(definition.Colors.Count, definition.Sources.Count);
    }

    // The colors of a VS Code theme file, with its include chain resolved by hand: the including file wins.
    private static Dictionary<string, Color> ReadWorkbenchColors(string path)
    {
        var options = new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };
        using var document = JsonDocument.Parse(File.ReadAllText(path), options);

        var colors = new Dictionary<string, Color>(StringComparer.Ordinal);

        if (document.RootElement.TryGetProperty("include", out var include) && include.GetString() is { } includePath)
        {
            foreach (var pair in ReadWorkbenchColors(Path.GetFullPath(Path.Combine(Path.GetDirectoryName(path) ?? string.Empty, includePath))))
                colors[pair.Key] = pair.Value;
        }

        if (document.RootElement.TryGetProperty("colors", out var own) && own.ValueKind == JsonValueKind.Object)
        {
            foreach (var member in own.EnumerateObject())
            {
                if (member.Value.ValueKind == JsonValueKind.String && TryParseColor(member.Value.GetString() ?? string.Empty, out var color))
                    colors[member.Name] = color;
            }
        }

        return colors;
    }

    private static bool TryParseColor(string text, out Color color)
    {
        color = default;

        try
        {
            if (VsCodeColorExpressionParser.Parse(text) is not VsCodeLiteralExpression literal)
                return false;

            color = literal.Color;

            return true;
        }
        catch (VsCodeColorParseException)
        {
            return false;
        }
    }
}
