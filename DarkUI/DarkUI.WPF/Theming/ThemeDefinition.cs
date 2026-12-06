using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Media;
using DarkUI.WPF.Theming.VsCode;

namespace DarkUI.WPF.Theming;

/// <summary>Where the colour of a token in a <see cref="ThemeDefinition"/> came from.</summary>
public enum TokenSource
{
    /// <summary>The value of the built-in token table.</summary>
    BuiltIn,

    /// <summary>The <c>darkui</c> object of the theme file.</summary>
    Override,

    /// <summary>A VS Code key that the theme file defines.</summary>
    ThemeKey,

    /// <summary>The default of a VS Code key that the theme file does not define.</summary>
    VsCodeDefault,

    /// <summary>The derivation rule of the token.</summary>
    Rule,

    /// <summary>The value of the base built-in theme: nothing else gave the token a colour.</summary>
    BaseTheme
}

/// <summary>A complete theme: a colour for every token and legacy token of the table, ready for <see cref="ThemeManager.Apply(ThemeDefinition)"/>.</summary>
/// <param name="Name">The name of the theme.</param>
/// <param name="Kind">The VS Code theme type.</param>
/// <param name="BaseTheme">The built-in theme that supplies the resources no token reproduces (numbers, flags, old dock keys) and, for Classic, its templates.</param>
/// <param name="Colors">The colour of every token and legacy token by name.</param>
/// <param name="Sources">Where each colour came from, by token name.</param>
/// <param name="Issues">The problems that were found while reading and resolving the theme.</param>
/// <param name="TextRendering">How the theme asks WPF to render text. Classic is <see cref="ThemeTextRendering.Aliased"/>, every other built-in theme is <see cref="ThemeTextRendering.Auto"/>.</param>
public sealed record ThemeDefinition(
    string Name,
    VsCodeThemeKind Kind,
    Theme BaseTheme,
    IReadOnlyDictionary<string, Color> Colors,
    IReadOnlyDictionary<string, TokenSource> Sources,
    IReadOnlyList<ThemeIssue> Issues,
    ThemeTextRendering TextRendering = ThemeTextRendering.Auto)
{
    /// <summary><see langword="true"/> when the theme is dark: its <see cref="Kind"/> is <see cref="VsCodeThemeKind.Dark"/> or <see cref="VsCodeThemeKind.HighContrastDark"/>. Classic is a light theme.</summary>
    public bool IsDark
        => Kind is VsCodeThemeKind.Dark or VsCodeThemeKind.HighContrastDark;

    /// <summary>
    /// <see langword="true"/> when every colour of the theme is a value of the built-in token table (the definition came from <see cref="FromBuiltIn(Theme)"/>), so
    /// <see cref="BaseTheme"/> applied from the table gives the same theme and the Dark brightness option can act on it. A resolved theme file is not built in, even
    /// when it resolves to the same colours.
    /// </summary>
    public bool IsBuiltIn
        => Sources.Count > 0 && Sources.Values.All(static source => source == TokenSource.BuiltIn);

    /// <summary>The names of the tokens that took their colour from the base built-in theme. A resolved sparse theme should have none.</summary>
    public IReadOnlyList<string> BaseThemeTokens
        => [.. Sources.Where(static pair => pair.Value == TokenSource.BaseTheme).Select(static pair => pair.Key)];

    /// <summary>Makes the definition of a built-in theme from the values of the embedded token table.</summary>
    public static ThemeDefinition FromBuiltIn(Theme theme)
        => FromBuiltIn(theme, TokenTable.Instance);

    /// <summary>Makes the definition of a built-in theme from the values of a token table.</summary>
    public static ThemeDefinition FromBuiltIn(Theme theme, TokenTable table)
    {
        var colors = new Dictionary<string, Color>(StringComparer.Ordinal);

        foreach (var token in table.Tokens)
            colors[token.Name] = token.Values[theme];

        foreach (var token in table.LegacyTokens)
            colors[token.Name] = token.Values[theme];

        return FromBuiltIn(theme, colors);
    }

    internal static ThemeDefinition FromBuiltIn(Theme theme, IReadOnlyDictionary<string, Color> colors)
        => new(
            theme is Theme.WinRoomEdit ? "Classic" : theme.ToString(),
            theme is Theme.Dark or Theme.Black ? VsCodeThemeKind.Dark : VsCodeThemeKind.Light,
            theme,
            colors.ToFrozenDictionary(StringComparer.Ordinal),
            colors.Keys.ToFrozenDictionary(static name => name, static _ => TokenSource.BuiltIn, StringComparer.Ordinal),
            [],
            GetBuiltInTextRendering(theme));

    /// <summary>Gets the text rendering of a built-in theme: aliased for Classic (the look of Windows XP), auto for the others.</summary>
    public static ThemeTextRendering GetBuiltInTextRendering(Theme theme)
        => theme is Theme.WinRoomEdit ? ThemeTextRendering.Aliased : ThemeTextRendering.Auto;
}
