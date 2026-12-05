using System.Windows.Media;
using DarkUI.WPF.Theming.VsCode;

namespace DarkUI.WPF.Tests.Theming.VsCode;

/// <summary>
/// The VS Code colour defaults parse, resolve without cycles, let theme values flow into their dependants, and the colour functions give
/// the numbers that VS Code's formulas (base/common/color.ts, platform/theme/common/colorUtils.ts) give. The expected values of the
/// functions are worked out by hand in the comments.
/// </summary>
[TestClass]
public class VsCodeColorResolverTests
{
    private static readonly VsCodeThemeKind[] s_kinds = Enum.GetValues<VsCodeThemeKind>();

    private static readonly Dictionary<string, Color> s_noTheme = [];

    [TestMethod]
    public void EveryKeyParsesForEveryKind()
    {
        var defaults = VsCodeColorDefaults.Instance;

        Assert.AreEqual(462, defaults.Keys.Count);

        foreach (string key in defaults.Keys)
        {
            foreach (var kind in s_kinds)
                _ = defaults.GetExpression(key, kind);
        }

        Assert.IsNotNull(defaults.GetExpression("checkbox.disabled.background", VsCodeThemeKind.Dark));
        Assert.IsNotNull(defaults.GetExpression("editor.selectionHighlightBackground", VsCodeThemeKind.Light));
    }

    [TestMethod]
    public void BadExpressionsThrowParseException()
    {
        foreach (string text in new[] { "", "#12", "#GGGGGG", "@", "lighten(@a)", "lighten(@a, 0.1", "unknown(@a, 1)", "transparent(0.5, @a)", "#FFFFFF x" })
            Assert.ThrowsException<VsCodeColorParseException>(() => VsCodeColorExpressionParser.Parse(text), text);
    }

    [TestMethod]
    public void EmptyThemeResolvesWithoutCycles()
    {
        foreach (var kind in s_kinds)
        {
            var result = VsCodeColorResolver.ResolveWithDiagnostics(kind, s_noTheme);

            Assert.AreEqual(0, result.CycleKeys.Count, kind.ToString());
            Assert.IsTrue(result.Colors.Count > 300, kind.ToString());
            Assert.IsFalse(result.Colors.ContainsKey("selection.background"), "A key whose default is null has no entry.");
        }
    }

    [TestMethod]
    public void LiteralDefaultsComeThroughUnchanged()
    {
        var colors = VsCodeColorResolver.Resolve(VsCodeThemeKind.Dark, s_noTheme);

        Assert.AreEqual(Color.FromRgb(0x2A, 0x2D, 0x2E), colors["list.hoverBackground"]);
        Assert.AreEqual(Color.FromArgb(0x50, 0x5A, 0x5D, 0x5E), colors["toolbar.hoverBackground"]);
        Assert.AreEqual(Color.FromRgb(0x00, 0x7F, 0xD4), colors["focusBorder"]);
        Assert.AreEqual(Color.FromArgb(0x80, 0xCC, 0xCC, 0xCC), colors["disabledForeground"]);
    }

    [TestMethod]
    public void ThemeValueOverridesDefaultAndFlowsIntoDependants()
    {
        var theme = new Dictionary<string, Color> { ["focusBorder"] = Color.FromRgb(0xFF, 0x00, 0x00) };
        var colors = VsCodeColorResolver.Resolve(VsCodeThemeKind.Dark, theme);

        Assert.AreEqual(Color.FromRgb(0xFF, 0x00, 0x00), colors["focusBorder"]);

        // inputOption.activeBackground = transparent(@focusBorder, 0.4): alpha 1 * 0.4 = 0.4, byte = round(0.4 * 255) = 102.
        Assert.AreEqual(Color.FromArgb(102, 0xFF, 0x00, 0x00), colors["inputOption.activeBackground"]);
    }

    [TestMethod]
    public void UnknownThemeKeysPassThrough()
    {
        var theme = new Dictionary<string, Color> { ["darkui.something"] = Color.FromArgb(1, 2, 3, 4) };
        var colors = VsCodeColorResolver.Resolve(VsCodeThemeKind.Light, theme);

        Assert.AreEqual(Color.FromArgb(1, 2, 3, 4), colors["darkui.something"]);
    }

    [TestMethod]
    public void IfDefinedThenElseFollowsWhetherTheThemeSetsTheKey()
    {
        // Light: ifDefinedThenElse(@list.activeSelectionBackground, @list.highlightForeground, #BBE7FF).
        var unset = VsCodeColorResolver.Resolve(VsCodeThemeKind.Light, s_noTheme);
        var set = VsCodeColorResolver.Resolve(VsCodeThemeKind.Light, new Dictionary<string, Color> { ["list.activeSelectionBackground"] = Colors.Red });

        Assert.AreEqual(Color.FromRgb(0xBB, 0xE7, 0xFF), unset["list.focusHighlightForeground"]);
        Assert.AreEqual(Color.FromRgb(0x00, 0x66, 0xBF), set["list.focusHighlightForeground"]);
    }

    [TestMethod]
    public void UnknownReferenceHasNoColour()
    {
        // The registered defaults hold no cycle (EmptyThemeResolvesWithoutCycles), so the cycle guard cannot be reached from outside.
        Assert.IsNull(Eval("@no.such.key"));
    }

    [TestMethod]
    public void Lighten()
    {
        // #204080 = (32, 64, 128). max = 128/255 = 0.502, min = 32/255 = 0.125, l = 0.3137 -> 0.314, chroma = 0.3765, s = 0.3765 / (2 * 0.3137) = 0.6,
        // hue: max is blue, (r - g) / chroma + 4 = 3.6667, * 60 = 220.
        // lighten(0.5): l = 0.314 + 0.314 * 0.5 = 0.471. HSL -> RGB: q = l * (1 + s) = 0.7536, p = 2l - q = 0.1884, h = 220 / 360.
        // r = p = 0.1884 -> 48.04 -> 48; g = p + (q - p) * (2/3 - h) * 6 = 0.3768 -> 96.08 -> 96; b = q -> 192.17 -> 192.
        Assert.AreEqual(Color.FromRgb(48, 96, 192), Eval("lighten(#204080, 0.5)"));
    }

    [TestMethod]
    public void Darken()
    {
        // Same HSL (220, 0.6, 0.314). darken(0.5): l = 0.314 - 0.157 = 0.157. q = 0.157 * 1.6 = 0.2512, p = 0.314 - 0.2512 = 0.0628.
        // r = p -> 16.01 -> 16; g = p + (q - p) * 1/3 = 0.1256 -> 32.03 -> 32; b = q -> 64.06 -> 64.
        Assert.AreEqual(Color.FromRgb(16, 32, 64), Eval("darken(#204080, 0.5)"));
    }

    [TestMethod]
    public void Transparent()
    {
        // #20408080: alpha 128 / 255 = 0.50196 -> 0.502 (three decimals). transparent(0.5): 0.502 * 0.5 = 0.251 -> 0.251 * 255 = 64.005 -> 64.
        Assert.AreEqual(Color.FromArgb(64, 0x20, 0x40, 0x80), Eval("transparent(#20408080, 0.5)"));
    }

    [TestMethod]
    public void WithOpacityReplacesTheAlpha()
    {
        // withOpacity(#20408080, 0.8): alpha is 0.8, not 0.502 * 0.8. 0.8 * 255 = 204.
        Assert.AreEqual(Color.FromArgb(204, 0x20, 0x40, 0x80), Eval("withOpacity(#20408080, 0.8)"));
    }

    [TestMethod]
    public void Opaque()
    {
        // makeOpaque(#FF000080 over #FFFFFF): a = 0.502. r = 255 - a * (255 - 255) = 255; g = 255 - 0.502 * (255 - 0) = 255 - 128.01 = 126.99,
        // truncated by "| 0" to 126 (not rounded to 127); b the same.
        Assert.AreEqual(Color.FromRgb(255, 126, 126), Eval("opaque(#FF000080, #FFFFFF)"));

        // Over a background that is not opaque the colour is returned as it is.
        Assert.AreEqual(Color.FromArgb(0x80, 0xFF, 0, 0), Eval("opaque(#FF000080, #FFFFFF80)"));
    }

    [TestMethod]
    public void Mix()
    {
        // mix(#000000, #FFFFFF, 0.33): 0 + (255 - 0) * 0.33 = 84.15 -> truncated to 84.
        Assert.AreEqual(Color.FromRgb(84, 84, 84), Eval("mix(#000000, #FFFFFF, 0.33)"));

        // mix(#FF0000, #0000FF, 0.5): r = 255 + (0 - 255) * 0.5 = 127.5 -> 127; g = 0; b = 0 + 255 * 0.5 = 127.5 -> 127.
        Assert.AreEqual(Color.FromRgb(127, 0, 127), Eval("mix(#FF0000, #0000FF, 0.5)"));
    }

    [TestMethod]
    public void OneOf()
    {
        var theme = new Dictionary<string, Color> { ["x"] = Color.FromRgb(0x11, 0x22, 0x33) };

        // The first candidate that has a colour: @missing has none, @x is set by the theme.
        Assert.AreEqual(Color.FromRgb(0x11, 0x22, 0x33), Eval("oneOf(@missing, @x, #FF0000)", theme));
        Assert.AreEqual(Color.FromRgb(0xFF, 0, 0), Eval("oneOf(@missing, @x, #FF0000)"));
        Assert.IsNull(Eval("oneOf(@missing, @other)"));
    }

    [TestMethod]
    public void LessProminentOverALighterBackground()
    {
        // from = #204080 (darker than white). Relative luminance: components 32, 64, 128 -> 0.014444, 0.051269, 0.215861;
        // 0.2126 * 0.014444 + 0.7152 * 0.051269 + 0.0722 * 0.215861 = 0.055324 -> 0.0553 (four decimals). White is 1.
        // getLighterColor: factor = 0.5 * (1 - 0.0553) / 1 = 0.47235; lighten: l = 0.314 + 0.314 * 0.47235 = 0.4623 -> 0.462, (h, s) = (220, 0.6).
        // q = 0.462 * 1.6 = 0.7392, p = 0.924 - 0.7392 = 0.1848: r = p -> 47.12 -> 47; g = p + (q - p) / 3 = 0.3696 -> 94.25 -> 94; b = q -> 188.5 -> 188.
        // transparent(0.6): alpha 0.6 -> 153.
        Assert.AreEqual(Color.FromArgb(153, 47, 94, 188), Eval("lessProminent(#204080, #FFFFFF, 0.5, 0.6)"));
    }

    [TestMethod]
    public void LessProminentOverADarkerBackground()
    {
        // from = white is not darker than #204080, so getDarkerColor: factor = 0.5 * (1 - 0.0553) / 1 = 0.47235; darken white (l = 1, s = 0):
        // l = 1 - 0.47235 = 0.52765 -> 0.528 (three decimals); grey: 0.528 * 255 = 134.64 -> 135. Alpha 0.6 -> 153.
        Assert.AreEqual(Color.FromArgb(153, 135, 135, 135), Eval("lessProminent(#FFFFFF, #204080, 0.5, 0.6)"));
    }

    [TestMethod]
    public void LessProminentWithoutABackgroundFadesTheColour()
    {
        // No background: from.transparent(factor * transparency) = 1 * (0.5 * 0.6) = 0.3 -> 0.3 * 255 = 76.5 -> 77 (JavaScript rounds half up).
        Assert.AreEqual(Color.FromArgb(77, 0x20, 0x40, 0x80), Eval("lessProminent(#204080, @missing, 0.5, 0.6)"));
    }

    private static Color? Eval(string expression, IReadOnlyDictionary<string, Color>? theme = null)
        => VsCodeColorResolver.Evaluate(VsCodeThemeKind.Dark, VsCodeColorExpressionParser.Parse(expression), theme ?? s_noTheme);
}
