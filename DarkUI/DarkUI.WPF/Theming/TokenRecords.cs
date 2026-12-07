using System.Collections.Generic;
using System.Windows.Media;
using DarkUI.WPF.Theming.VsCode;

namespace DarkUI.WPF.Theming;

/// <summary>The kind of a colour token. It decides how alpha is treated in user themes.</summary>
public enum TokenKind
{
    /// <summary>An opaque fill with a parent token.</summary>
    Surface,

    /// <summary>A state layer with its alpha in the colour.</summary>
    Overlay,

    /// <summary>A stroke, separator, focus or accent colour.</summary>
    Border,

    /// <summary>A foreground or glyph colour.</summary>
    Text,

    /// <summary>A high-contrast outline.</summary>
    Outline,

    /// <summary>A popup shadow colour.</summary>
    Shadow
}

/// <summary>A colour token of the table: a name, its kind, its parent surface and its built-in value on each theme.</summary>
/// <param name="Name">The token name, such as <c>Color_Surface</c>.</param>
/// <param name="Kind">The kind of the token.</param>
/// <param name="Parent">The parent token of a surface, or <see langword="null"/>.</param>
/// <param name="Values">The built-in colour on each of the four themes.</param>
/// <param name="VsCodeKeys">The VS Code colour keys that the token maps to, the primary key first. Empty for a DarkUI-only token.</param>
/// <param name="Rule">The rule that derives the token from other tokens and VS Code keys, or <see langword="null"/> when it has none.</param>
/// <param name="MinContrast">The least contrast ratio that a separator keeps over <c>Color_Surface</c> in a theme that is resolved from a file (not an override, not a high contrast theme), or <see langword="null"/> for none.</param>
public sealed record ColorToken(
    string Name, TokenKind Kind, string? Parent, IReadOnlyDictionary<Theme, Color> Values, IReadOnlyList<string> VsCodeKeys, TokenRule? Rule, double? MinContrast = null);

/// <summary>A token that only exists so that an old key keeps its value: it differs from its base token on some themes.</summary>
/// <param name="Name">The token name, such as <c>Legacy_Color_Border_Low</c>.</param>
/// <param name="Base">The token that the legacy token follows in user themes, or <see langword="null"/> when it has a rule of its own.</param>
/// <param name="Values">The built-in colour on each of the four themes.</param>
/// <param name="Rule">The rule that derives the token in user themes, or <see langword="null"/> when it has none.</param>
public sealed record LegacyToken(string Name, string? Base, IReadOnlyDictionary<Theme, Color> Values, TokenRule? Rule);

/// <summary>A derivation rule of a token: one expression for every theme kind, or one expression per kind.</summary>
/// <param name="Default">The expression for the kinds that have no expression of their own, or <see langword="null"/>.</param>
/// <param name="ByKind">The expressions of the kinds that differ.</param>
public sealed record TokenRule(VsCodeColorExpression? Default, IReadOnlyDictionary<VsCodeThemeKind, VsCodeColorExpression> ByKind)
{
    /// <summary>Gets the expression for a theme kind, or <see langword="null"/> when the rule has none for it.</summary>
    public VsCodeColorExpression? For(VsCodeThemeKind kind)
        => ByKind.TryGetValue(kind, out var expression) ? expression : Default;
}

/// <summary>An old resource key that reads the value of a token.</summary>
/// <param name="Key">The old key, such as <c>Brush_Background</c> or <c>[ResourceKeys.Background]</c>.</param>
/// <param name="Target">The name of the token or legacy token that the key reads.</param>
public sealed record TokenAlias(string Key, string Target);

/// <summary>The kind of resource that a <see cref="CompatEntry"/> defines.</summary>
public enum CompatKind
{
    /// <summary>A <see cref="Color"/>.</summary>
    Color,

    /// <summary>A frozen <see cref="SolidColorBrush"/>.</summary>
    Brush,

    /// <summary>A <see cref="double"/>.</summary>
    Number,

    /// <summary>A <see cref="bool"/>.</summary>
    Flag
}

/// <summary>The value of a <see cref="CompatEntry"/> on one theme. Which member counts depends on the kind of the entry.</summary>
/// <param name="Color">The colour of a colour or a brush.</param>
/// <param name="Number">The value of a number.</param>
/// <param name="Flag">The value of a flag.</param>
/// <param name="Opacity">The opacity of a brush.</param>
public readonly record struct CompatValue(Color Color, double Number, bool Flag, double Opacity);

/// <summary>
/// A resource of an old palette that no token reproduces: a number, a flag, an unused colour, or a value of the classic dock copy. It
/// takes the place of an alias on the themes that it has a value for.
/// </summary>
/// <param name="Key">The old key.</param>
/// <param name="Kind">The kind of resource.</param>
/// <param name="Values">The values on the themes that the entry applies to.</param>
public sealed record CompatEntry(string Key, CompatKind Kind, IReadOnlyDictionary<Theme, CompatValue> Values);

/// <summary>The tokens that follow one colour of the DarkUI brightness option (<c>Config.Colors</c>) on the Dark theme.</summary>
/// <param name="Source">The name of the <c>Config.Colors</c> colour, such as <c>LightText</c>.</param>
/// <param name="Tokens">The tokens and legacy tokens whose colour is replaced; their alpha is kept.</param>
public sealed record BrightnessRule(string Source, IReadOnlyList<string> Tokens);

/// <summary>A token that follows the brightness option by composition: a veil colour at an alpha over a brightness colour.</summary>
/// <param name="Token">The token that is recomposed.</param>
/// <param name="Over">The name of the <c>Config.Colors</c> colour below the veil.</param>
/// <param name="Veil">The token or legacy token that holds the veil colour.</param>
/// <param name="Alpha">The opacity of the veil.</param>
public sealed record BrightnessComposition(string Token, string Over, string Veil, double Alpha);
