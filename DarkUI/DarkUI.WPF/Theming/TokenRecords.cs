using System.Collections.Generic;
using System.Windows.Media;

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
public sealed record ColorToken(string Name, TokenKind Kind, string? Parent, IReadOnlyDictionary<Theme, Color> Values);

/// <summary>A token that only exists so that an old key keeps its value: it differs from its base token on some themes.</summary>
/// <param name="Name">The token name, such as <c>Legacy_Color_Border_Low</c>.</param>
/// <param name="Base">The token that the legacy token follows in user themes, or <see langword="null"/> when it has a rule of its own.</param>
/// <param name="Values">The built-in colour on each of the four themes.</param>
public sealed record LegacyToken(string Name, string? Base, IReadOnlyDictionary<Theme, Color> Values);

/// <summary>An old resource key that reads the value of a token.</summary>
/// <param name="Key">The old key, such as <c>Brush_Background</c> or <c>[ResourceKeys.Background]</c>.</param>
/// <param name="Target">The name of the token or legacy token that the key reads.</param>
public sealed record TokenAlias(string Key, string Target);
