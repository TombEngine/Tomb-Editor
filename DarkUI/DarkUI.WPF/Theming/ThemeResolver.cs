using System;
using System.Collections.Concurrent;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Media;
using DarkUI.WPF.Theming.VsCode;

namespace DarkUI.WPF.Theming;

/// <summary>
/// Turns the colors of a VS Code color theme and its <c>darkui</c> overrides into a complete <see cref="ThemeDefinition"/>. It works in VS Code's key
/// space first, so a sparse theme looks as it does in VS Code (review 1, S3):
/// <list type="number">
/// <item>The override of a token that maps to VS Code keys is written back as its primary key, so the keys that depend on it follow it.</item>
/// <item><see cref="VsCodeColorResolver"/> resolves every VS Code key for the theme kind.</item>
/// <item>A mapped token takes the first key of its chain that the theme defines, else the first key with a default, else its rule, else the
/// value of the base built-in theme.</item>
/// <item>A DarkUI-only token takes its override, else its rule, else the base value. A rule reads tokens that are resolved first.</item>
/// <item>A surface with alpha is composed over its parent token; a root surface over the base theme's value of the same token (S2).</item>
/// </list>
/// Overlay, border, text, outline and shadow tokens keep their alpha.
/// </summary>
public static class ThemeResolver
{
    /// <summary>
    /// Gets the border tokens whose edge the resolver keeps visible, each with the fill tokens of the controls that it frames: the combo box draws
    /// <c>Color_ComboBox_Background</c> and <c>Color_Control_Background</c>, the text box <c>Color_Input_Background</c>, the number box
    /// <c>Color_Control_Background</c>, the button <c>Color_Button_Background</c> and the check box <c>Color_CheckBox_Background</c>.
    /// </summary>
    public static IReadOnlyDictionary<string, IReadOnlyList<string>> ControlEdgeFills { get; } = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal)
    {
        ["Color_Dropdown_Border"] = ["Color_ComboBox_Background", "Color_Control_Background"],
        ["Color_Input_Border"] = ["Color_Input_Background", "Color_Control_Background"],
        ["Color_Button_Border"] = ["Color_Button_Background"],
        ["Color_CheckBox_Border"] = ["Color_CheckBox_Background"]
    }.ToFrozenDictionary(StringComparer.Ordinal);

    private static readonly ConcurrentDictionary<string, BaseColors> s_baseColors = new(StringComparer.Ordinal);

    /// <summary>Gets the built-in theme that supplies the base values for a theme kind: Dark, Light, Black for high contrast dark, Light for high contrast light.</summary>
    public static Theme GetBaseTheme(VsCodeThemeKind kind)
        => kind switch
        {
            VsCodeThemeKind.Light or VsCodeThemeKind.HighContrastLight => Theme.Light,
            VsCodeThemeKind.HighContrastDark => Theme.Black,
            _ => Theme.Dark
        };

    /// <summary>Resolves a theme with the embedded token table.</summary>
    /// <param name="name">The name of the theme.</param>
    /// <param name="kind">The theme type.</param>
    /// <param name="workbenchColors">The <c>colors</c> of the theme, with includes resolved.</param>
    /// <param name="overrides">The token overrides of the <c>darkui</c> object, by token name.</param>
    public static ThemeDefinition Resolve(
        string name, VsCodeThemeKind kind, IReadOnlyDictionary<string, Color> workbenchColors, IReadOnlyDictionary<string, Color> overrides)
        => Resolve(name, kind, workbenchColors, overrides, [], TokenTable.Instance);

    /// <summary>Resolves a theme with the embedded token table and the overrides of a section that <see cref="DarkUiSectionReader"/> read.</summary>
    /// <param name="name">The name of the theme.</param>
    /// <param name="kind">The theme type.</param>
    /// <param name="workbenchColors">The <c>colors</c> of the theme, with includes resolved.</param>
    /// <param name="section">
    /// The section; its issues are added to the issues of the result. When it names a <see cref="DarkUiSection.Base"/>, the <c>colors</c> and the <c>darkui</c> overrides of that
    /// built-in theme lie under the theme's own, so what the file leaves out takes the built-in theme's colors instead of VS Code's defaults; an override of the base
    /// gives way to a key of the file that its token maps to.
    /// </param>
    public static ThemeDefinition Resolve(string name, VsCodeThemeKind kind, IReadOnlyDictionary<string, Color> workbenchColors, DarkUiSection section)
    {
        TokenTable table = TokenTable.Instance;
        IReadOnlyDictionary<string, Color> colors = workbenchColors;
        IReadOnlyDictionary<string, Color> overrides = section.Overrides;

        if (section.Base is { } baseTheme)
            (colors, overrides) = LayOnBase(GetBaseColors(baseTheme), workbenchColors, section.Overrides, table);

        return Resolve(name, kind, colors, overrides, section.Issues, table, section.TextRendering);
    }

    /// <summary>Resolves a theme.</summary>
    /// <param name="name">The name of the theme.</param>
    /// <param name="kind">The theme type.</param>
    /// <param name="workbenchColors">The <c>colors</c> of the theme, with includes resolved.</param>
    /// <param name="overrides">The token overrides of the <c>darkui</c> object, by token name. Names that are not tokens of the table are ignored.</param>
    /// <param name="issues">Problems found earlier, such as while reading the file; they come first in the result.</param>
    /// <param name="table">The token table.</param>
    /// <param name="textRendering">The text rendering of the theme, from the <c>textRendering</c> member of the <c>darkui</c> object.</param>
    public static ThemeDefinition Resolve(
        string name,
        VsCodeThemeKind kind,
        IReadOnlyDictionary<string, Color> workbenchColors,
        IReadOnlyDictionary<string, Color> overrides,
        IReadOnlyList<ThemeIssue> issues,
        TokenTable table,
        ThemeTextRendering textRendering = ThemeTextRendering.Auto)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(workbenchColors);
        ArgumentNullException.ThrowIfNull(overrides);
        ArgumentNullException.ThrowIfNull(issues);
        ArgumentNullException.ThrowIfNull(table);

        return new Run(name, kind, workbenchColors, overrides, issues, table, textRendering).Resolve();
    }

    // The colors of a built-in theme file, read once: a base is the same for every theme that names it.
    private static BaseColors GetBaseColors(BuiltInTheme baseTheme)
        => s_baseColors.GetOrAdd(baseTheme.Id, static (_, theme) =>
        {
            string text = theme.ReadText();

            return new BaseColors(DarkUiSectionReader.ReadWorkbenchColors(text), DarkUiSectionReader.Read(text).Overrides);
        }, baseTheme);

    // The base lies under the file: the file wins every key and every override, and a base override of a token that maps to a key of the file is dropped, because
    // step a of the resolver would otherwise write it over that key.
    private static (IReadOnlyDictionary<string, Color> Colors, IReadOnlyDictionary<string, Color> Overrides) LayOnBase(
        BaseColors baseColors, IReadOnlyDictionary<string, Color> workbenchColors, IReadOnlyDictionary<string, Color> overrides, TokenTable table)
    {
        var colors = new Dictionary<string, Color>(baseColors.WorkbenchColors, StringComparer.Ordinal);

        foreach (var pair in workbenchColors)
            colors[pair.Key] = pair.Value;

        var keysOfTokens = table.Tokens.ToDictionary(static token => token.Name, static token => token.VsCodeKeys, StringComparer.Ordinal);
        var merged = new Dictionary<string, Color>(StringComparer.Ordinal);

        foreach (var pair in baseColors.Overrides)
        {
            if (!keysOfTokens.TryGetValue(pair.Key, out var keys) || !keys.Any(workbenchColors.ContainsKey))
                merged[pair.Key] = pair.Value;
        }

        foreach (var pair in overrides)
            merged[pair.Key] = pair.Value;

        return (colors, merged);
    }

    /// <summary>Composes a color over an opaque or translucent color below it, with the rounding that the resolver uses for surfaces and borders.</summary>
    /// <param name="color">The color on top; its alpha says how much of the color below shows through.</param>
    /// <param name="below">The color below; the result has its alpha.</param>
    public static Color ComposeOver(Color color, Color below)
    {
        double alpha = color.A / 255.0;

        return Color.FromArgb(
            below.A,
            Mix(color.R, below.R, alpha),
            Mix(color.G, below.G, alpha),
            Mix(color.B, below.B, alpha));
    }

    private static byte Mix(byte top, byte bottom, double alpha)
        => (byte)Math.Round((top * alpha) + (bottom * (1.0 - alpha)), MidpointRounding.AwayFromZero);

    private sealed record BaseColors(IReadOnlyDictionary<string, Color> WorkbenchColors, IReadOnlyDictionary<string, Color> Overrides);

    private sealed class Run
    {
        private const double VisibleEdgeRatio = 1.5;
        private const double HiddenEdgeRatio = 1.2;
        private const double DerivedEdgeRatio = 1.6;

        // The window background, and the backgrounds of a panel header and of a sunken panel, which the controls sit on.
        private static readonly string[] s_edgeSurfaces = ["Color_Surface", "Color_Surface_Header", "Color_Surface_Sunken"];

        private readonly string _name;
        private readonly VsCodeThemeKind _kind;
        private readonly Theme _baseTheme;
        private readonly IReadOnlyDictionary<string, Color> _overrides;
        private readonly TokenTable _table;
        private readonly ThemeTextRendering _textRendering;
        private readonly Dictionary<string, Color> _keyed;
        private readonly Dictionary<string, ColorToken> _tokens;
        private readonly Dictionary<string, LegacyToken> _legacyTokens;
        private readonly Dictionary<string, Color> _colors = new(StringComparer.Ordinal);
        private readonly Dictionary<string, TokenSource> _sources = new(StringComparer.Ordinal);
        private readonly HashSet<string> _inProgress = new(StringComparer.Ordinal);
        private readonly List<ThemeIssue> _issues;
        private IReadOnlyDictionary<string, Color> _resolvedKeys = FrozenDictionary<string, Color>.Empty;

        public Run(
            string name,
            VsCodeThemeKind kind,
            IReadOnlyDictionary<string, Color> workbenchColors,
            IReadOnlyDictionary<string, Color> overrides,
            IReadOnlyList<ThemeIssue> issues,
            TokenTable table,
            ThemeTextRendering textRendering)
        {
            _name = name;
            _kind = kind;
            _baseTheme = GetBaseTheme(kind);
            _overrides = overrides;
            _table = table;
            _textRendering = textRendering;
            _issues = [.. issues];
            _tokens = table.Tokens.ToDictionary(static token => token.Name, StringComparer.Ordinal);
            _legacyTokens = table.LegacyTokens.ToDictionary(static token => token.Name, StringComparer.Ordinal);
            _keyed = new Dictionary<string, Color>(workbenchColors, StringComparer.Ordinal);
        }

        public ThemeDefinition Resolve()
        {
            // Step a: the overrides of mapped tokens become their primary VS Code key, so that dependants follow them.
            foreach (var token in _table.Tokens)
            {
                if (token.VsCodeKeys.Count > 0 && _overrides.TryGetValue(token.Name, out var value))
                    _keyed[token.VsCodeKeys[0]] = value;
            }

            // Step b.
            _resolvedKeys = VsCodeColorResolver.Resolve(_kind, _keyed);

            // Steps c to e.
            foreach (string tokenName in _tokens.Keys.Concat(_legacyTokens.Keys))
                Get(tokenName);

            return new ThemeDefinition(_name, _kind, _baseTheme, _colors.ToFrozenDictionary(StringComparer.Ordinal), _sources.ToFrozenDictionary(StringComparer.Ordinal), _issues, _textRendering);
        }

        private Color? Get(string name)
        {
            if (_colors.TryGetValue(name, out var known))
                return known;

            if (!_tokens.ContainsKey(name) && !_legacyTokens.ContainsKey(name))
                return null;

            if (!_inProgress.Add(name))
            {
                if (!_issues.Any(issue => issue.Kind == ThemeIssueKind.RuleCycle && issue.Subject == name))
                    _issues.Add(new ThemeIssue(ThemeIssueKind.RuleCycle, name, $"The rule of {name} reads itself through other tokens."));

                return null;
            }

            var (color, source) = _tokens.TryGetValue(name, out var token) ? ResolveToken(token) : ResolveLegacy(_legacyTokens[name]);

            _inProgress.Remove(name);
            _colors[name] = color;
            _sources[name] = source;

            return color;
        }

        private (Color Color, TokenSource Source) ResolveToken(ColorToken token)
        {
            var (color, source) = token.VsCodeKeys.Count > 0 ? ResolveMapped(token) : ResolveUnmapped(token.Name, token.Rule);
            var given = color;

            if (token.Kind == TokenKind.Surface && color.A < 255)
                color = ComposeSurface(token, color);

            if (token.MinContrast is { } minimum && source != TokenSource.Override && !IsHighContrast)
                color = KeepMinimumContrast(color, minimum, token.MinContrastOver, token.MinContrastStates ?? []);

            if (ControlEdgeFills.TryGetValue(token.Name, out var fills) && source != TokenSource.Override)
                color = KeepEdgeVisible(token.Name, given, color, source, fills);

            return (color, source);
        }

        // The edge of a control that the theme leaves out, or draws so that the control cannot be seen (owner item F79). It refines VS Code's own defaults:
        // dropdown.border is the color of dropdown.background in a dark theme, and button.secondaryBorder, input.border and checkbox.border are transparent or
        // near the surface. VS Code seats the controls on panels whose color differs from the control's, so it can do without an edge; here a control often sits
        // on Color_Surface itself, and a combo box whose fill, border and surface are one color is not there at all.
        //
        // An edge or a fill is visible when it is VisibleEdgeRatio to each surface that a control sits on (the window background, and the header and sunken
        // backgrounds of a panel or a group). The rule is the same for a defaulted border (the VS Code default, the rule, the base theme) and for one that the
        // theme sets with a VS Code key; a darkui override always stays.
        // - A border that is the color of a control's fill (VS Code's way to say "no border"; judged on the color as it was given, before the minimum contrast
        //   moved it) stays when every such fill is visible: the control shows by its fill. Otherwise it is replaced.
        // - Any other border stays when it is visible. A border that the theme sets with a key stays when it is faint, too, as the theme's soft edge, unless it is
        //   under HiddenEdgeRatio on every surface over fills that are as faint: that is no edge at all. A faint border that nothing set is replaced.
        // A replaced border takes Color_Input_Border when that is visible, else an edge mixed from the window background toward the text color until it is
        // DerivedEdgeRatio to the surfaces.
        private Color KeepEdgeVisible(string name, Color given, Color color, TokenSource source, IReadOnlyList<string> fillNames)
        {
            var surfaces = new List<Color>(s_edgeSurfaces.Length);

            foreach (string surfaceName in s_edgeSurfaces)
            {
                if (Get(surfaceName) is not { } surface)
                    return color;

                surfaces.Add(surface);
            }

            var fills = new List<Color>(fillNames.Count);

            foreach (string fillName in fillNames)
            {
                if (Get(fillName) is { } fill)
                    fills.Add(fill);
            }

            var sameAsFill = fills.Where(fill => ComposeOver(fill, surfaces[0]) == ComposeOver(given, surfaces[0])).ToList();

            if (sameAsFill.Count > 0)
            {
                if (sameAsFill.All(fill => IsVisibleOn(fill, surfaces)))
                    return color;
            }
            else if (IsVisibleOn(color, surfaces) || (source is TokenSource.ThemeKey && !IsHiddenOn(color, fills, surfaces)))
            {
                return color;
            }

            if (name != "Color_Input_Border" && Get("Color_Input_Border") is { } inputBorder && IsVisibleOn(inputBorder, surfaces))
                return inputBorder;

            return DeriveEdge(surfaces) ?? color;
        }

        // An edge that is faint on every surface, over fills that are faint on every surface: the control is not seen.
        private static bool IsHiddenOn(Color edge, IReadOnlyList<Color> fills, IReadOnlyList<Color> surfaces)
            => surfaces.All(surface => EdgeContrast(ComposeOver(edge, surface), surface) < HiddenEdgeRatio)
                && fills.All(fill => surfaces.All(surface => EdgeContrast(ComposeOver(fill, surface), surface) < HiddenEdgeRatio));

        private static bool IsVisibleOn(Color color, IReadOnlyList<Color> surfaces)
            => surfaces.All(surface => EdgeContrast(ComposeOver(color, surface), surface) >= VisibleEdgeRatio);

        // WCAG contrast without the rounding of VS Code's luminance, which is what a person or a test measures against 1.5:1.
        private static double EdgeContrast(Color first, Color second)
        {
            double a = ExactLuminance(first);
            double b = ExactLuminance(second);

            return (Math.Max(a, b) + 0.05) / (Math.Min(a, b) + 0.05);
        }

        private static double ExactLuminance(Color color)
            => (0.2126 * Linearize(color.R)) + (0.7152 * Linearize(color.G)) + (0.0722 * Linearize(color.B));

        private static double Linearize(byte channel)
        {
            double value = channel / 255.0;

            return value <= 0.03928 ? value / 12.92 : Math.Pow((value + 0.055) / 1.055, 2.4);
        }

        // The window background mixed toward the text color, the least that reaches DerivedEdgeRatio to every surface (a bisection, as in KeepMinimumContrast);
        // null when the text color does not reach it.
        private Color? DeriveEdge(IReadOnlyList<Color> surfaces)
        {
            if (Get("Color_Text") is not { } text)
                return null;

            var target = ComposeOver(text, surfaces[0]);

            bool Reaches(double amount)
                => surfaces.All(surface => EdgeContrast(Lerp(surfaces[0], target, amount), surface) >= DerivedEdgeRatio);

            if (!Reaches(1.0))
                return null;

            double low = 0.0;
            double high = 1.0;

            for (int step = 0; step < 24; step++)
            {
                double middle = (low + high) / 2.0;

                if (Reaches(middle))
                    high = middle;
                else
                    low = middle;
            }

            return Lerp(surfaces[0], target, high);
        }

        private bool IsHighContrast
            => _kind is VsCodeThemeKind.HighContrastDark or VsCodeThemeKind.HighContrastLight;

        // A separator that a theme draws at about the color of the surface under it is not seen (Tokyo Night draws its pane borders at 1.06:1, which VS Code can do because the
        // panes sit on the editor). It is mixed toward the text color until it reaches the least ratio over the surface; a fully transparent border stays, as the theme meant it.
        //
        // A token that is text on another token (the title bar foreground on the title bar background) names that token and moves toward black or white, whichever reads better on it: the text color
        // of the theme belongs to the surface of the window, and a theme can draw its title bar in an unrelated color.
        private Color KeepMinimumContrast(Color color, double minimum, string? over, IReadOnlyList<string> states)
        {
            if (color.A == 0 && over is null)
                return color;

            if (Get(over ?? "Color_Surface") is not { } surface)
                return color;

            var surfaces = new List<Color> { surface };

            foreach (string state in states)
            {
                if (Get(state) is { } overlay)
                    surfaces.Add(ComposeOver(overlay, surface));
            }

            Color target;

            if (over is null)
            {
                if (Get("Color_Text") is not { } text)
                    return color;

                // The text color is the farthest reach; when even that is not enough the color is left as it is.
                target = ComposeOver(text, surface);
            }
            else
            {
                target = LeastContrast(Colors.White, surfaces) >= LeastContrast(Colors.Black, surfaces) ? Colors.White : Colors.Black;
            }

            // A translucent color is measured as it is drawn over each surface, and moves as the opaque color that it is drawn as over the first one.
            if (LeastContrast(color, surfaces) >= minimum)
                return color;

            var seen = ComposeOver(color, surface);

            if (LeastContrast(target, surfaces) < minimum)
                return color;

            double low = 0.0;
            double high = 1.0;

            for (int step = 0; step < 24; step++)
            {
                double middle = (low + high) / 2.0;

                if (LeastContrast(Lerp(seen, target, middle), surfaces) >= minimum)
                    high = middle;
                else
                    low = middle;
            }

            // The result is opaque: a translucent border becomes the color that it was seen as, moved toward the text.
            return Lerp(seen, target, high);
        }

        private static double LeastContrast(Color color, List<Color> surfaces)
            => surfaces.Min(surface => Contrast(ComposeOver(color, surface), surface));

        private static Color Lerp(Color from, Color to, double amount)
            => Color.FromArgb(
                from.A,
                (byte)Math.Round(from.R + ((to.R - from.R) * amount), MidpointRounding.AwayFromZero),
                (byte)Math.Round(from.G + ((to.G - from.G) * amount), MidpointRounding.AwayFromZero),
                (byte)Math.Round(from.B + ((to.B - from.B) * amount), MidpointRounding.AwayFromZero));

        private static double Contrast(Color first, Color second)
        {
            double a = Luminance(first);
            double b = Luminance(second);

            return (Math.Max(a, b) + 0.05) / (Math.Min(a, b) + 0.05);
        }

        private static double Luminance(Color color)
            => VsCodeColor.FromColor(color).GetRelativeLuminance();

        private (Color Color, TokenSource Source) ResolveLegacy(LegacyToken token)
            => ResolveUnmapped(token.Name, token.Rule);

        private (Color Color, TokenSource Source) ResolveMapped(ColorToken token)
        {
            foreach (string key in token.VsCodeKeys)
            {
                if (_keyed.TryGetValue(key, out var defined))
                {
                    bool overridden = key == token.VsCodeKeys[0] && _overrides.ContainsKey(token.Name);

                    return (defined, overridden ? TokenSource.Override : TokenSource.ThemeKey);
                }
            }

            foreach (string key in token.VsCodeKeys)
            {
                if (_resolvedKeys.TryGetValue(key, out var fallback))
                    return (fallback, TokenSource.VsCodeDefault);
            }

            return EvaluateRule(token.Name, token.Rule);
        }

        private (Color Color, TokenSource Source) ResolveUnmapped(string name, TokenRule? rule)
            => _overrides.TryGetValue(name, out var value) ? (value, TokenSource.Override) : EvaluateRule(name, rule);

        private (Color Color, TokenSource Source) EvaluateRule(string name, TokenRule? rule)
        {
            // A rule reads the keys that the theme defines and VS Code's defaults for the others, so ifDefinedThenElse can tell the two apart.
            if (rule?.For(_kind) is { } expression
                && VsCodeColorResolver.Evaluate(_kind, expression, _keyed, Get) is { } color)
            {
                return (color, TokenSource.Rule);
            }

            return (BaseValue(name), TokenSource.BaseTheme);
        }

        private Color BaseValue(string name)
            => _tokens.TryGetValue(name, out var token) ? token.Values[_baseTheme] : _legacyTokens[name].Values[_baseTheme];

        // A surface with alpha lies over its parent. A root has no parent, so it lies over the base theme's value of the same token.
        private Color ComposeSurface(ColorToken token, Color color)
        {
            var below = token.Parent is not null && Get(token.Parent) is { } parent ? parent : BaseValue(token.Name);

            return ComposeOver(color, below);
        }
    }
}
