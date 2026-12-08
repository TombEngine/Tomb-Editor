using System.Collections.Generic;
using System.Windows.Media;
using DarkUI.WPF.Theming.VsCode;

namespace DarkUI.WPF.Theming;

/// <summary>The kind of a color token. It decides how alpha is treated in user themes.</summary>
public enum TokenKind
{
    /// <summary>An opaque fill with a parent token.</summary>
    Surface,

    /// <summary>A state layer with its alpha in the color.</summary>
    Overlay,

    /// <summary>A stroke, separator, focus or accent color.</summary>
    Border,

    /// <summary>A foreground or glyph color.</summary>
    Text,

    /// <summary>A high-contrast outline.</summary>
    Outline,

    /// <summary>A popup shadow color.</summary>
    Shadow
}

/// <summary>A color token of the table: a name, its kind, its parent surface and its built-in value on each theme.</summary>
/// <param name="Name">The token name, such as <c>Color_Surface</c>.</param>
/// <param name="Kind">The kind of the token.</param>
/// <param name="Parent">The parent token of a surface, or <see langword="null"/>.</param>
/// <param name="Values">The built-in color on each of the four themes.</param>
/// <param name="VsCodeKeys">The VS Code color keys that the token maps to, the primary key first. Empty for a DarkUI-only token.</param>
/// <param name="Rule">The rule that derives the token from other tokens and VS Code keys, or <see langword="null"/> when it has none.</param>
/// <param name="MinContrast">The least contrast ratio that a separator keeps over <c>Color_Surface</c> (or over <paramref name="MinContrastOver"/>) in a theme that is resolved from a file (not an override, not a high contrast theme), or <see langword="null"/> for none.</param>
/// <param name="MinContrastStates">The tokens, translucent or not, that are drawn over the surface of <paramref name="MinContrastOver"/> when the pointer is over it or presses it; the text keeps <paramref name="MinContrast"/> over each of them too. Empty for none.</param>
/// <param name="MinContrastOver">The token that <paramref name="MinContrast"/> is measured over, or <see langword="null"/> for <c>Color_Surface</c>. A token that names one is text on that token: it moves toward black or white, whichever reads better on it, and not toward <c>Color_Text</c>, which belongs to another surface.</param>
public sealed record ColorToken(
    string Name, TokenKind Kind, string? Parent, IReadOnlyDictionary<Theme, Color> Values, IReadOnlyList<string> VsCodeKeys, TokenRule? Rule, double? MinContrast = null, string? MinContrastOver = null, IReadOnlyList<string>? MinContrastStates = null);

/// <summary>A token that only exists so that an old key keeps its value: it differs from its base token on some themes.</summary>
/// <param name="Name">The token name, such as <c>Legacy_Color_Border_Low</c>.</param>
/// <param name="Base">The token that the legacy token follows in user themes, or <see langword="null"/> when it has a rule of its own.</param>
/// <param name="Values">The built-in color on each of the four themes.</param>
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
/// <param name="Color">The color of a color or a brush.</param>
/// <param name="Number">The value of a number.</param>
/// <param name="Flag">The value of a flag.</param>
/// <param name="Opacity">The opacity of a brush.</param>
public readonly record struct CompatValue(Color Color, double Number, bool Flag, double Opacity);

/// <summary>
/// A resource of an old palette that no token reproduces: a number, a flag, an unused color, or a value of the classic dock copy. It
/// takes the place of an alias on the themes that it has a value for.
/// </summary>
/// <param name="Key">The old key.</param>
/// <param name="Kind">The kind of resource.</param>
/// <param name="Values">The values on the themes that the entry applies to.</param>
public sealed record CompatEntry(string Key, CompatKind Kind, IReadOnlyDictionary<Theme, CompatValue> Values);
