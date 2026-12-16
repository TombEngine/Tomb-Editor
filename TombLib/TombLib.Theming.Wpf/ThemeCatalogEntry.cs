using DarkUI.WPF.Theming;
using DarkUI.WPF.Theming.VsCode;

namespace TombLib.Theming.Wpf;

/// <summary>
/// One theme that the user can pick: the identity that the settings store and the label that a picker shows.
/// </summary>
/// <param name="Id">The stable identity that the settings store; unique in the catalog, compared without regard to case.</param>
/// <param name="Label">The name that the picker shows.</param>
/// <param name="Origin">The group of the theme in the picker (the origin of a bundled theme, or <see cref="UserOrigin"/>).</param>
/// <param name="Source">Whether the theme is built in, bundled or the user's.</param>
/// <param name="Kind">
/// The VS Code kind of the theme. For a file theme the <c>uiTheme</c> of its manifest entry or package decides, then the <c>type</c> of the
/// file, then the luminance of its background (the rule of CodeKit); a high-contrast kind maps to the high-contrast kind of VS Code.
/// </param>
/// <param name="FilePath">The file that the theme was read from, or <see langword="null"/> for a built-in theme.</param>
public sealed record ThemeCatalogEntry(string Id, string Label, string Origin, ThemeSource Source, VsCodeThemeKind Kind, string? FilePath)
{
    /// <summary>
    /// The origin that the themes of the user's folder share.
    /// </summary>
    public const string UserOrigin = "Custom";

    /// <summary>
    /// The origin that the built-in themes share.
    /// </summary>
    public const string BuiltInOrigin = "DarkUI";

    /// <summary>
    /// Gets a value that tells whether the theme has a dark background: <see cref="Kind"/> is
    /// <see cref="VsCodeThemeKind.Dark"/> or <see cref="VsCodeThemeKind.HighContrastDark"/>.
    /// </summary>
    public bool IsDark
        => Kind is VsCodeThemeKind.Dark or VsCodeThemeKind.HighContrastDark;

    /// <summary>
    /// Gets the built-in theme that this entry stands for, or <see langword="null"/> for a theme of a file.
    /// </summary>
    internal BuiltInTheme? BuiltIn { get; init; }

    /// <summary>
    /// Gets the file as the catalog read it, or <see langword="null"/> for a built-in theme.
    /// </summary>
    internal LoadedTheme? Loaded { get; init; }

    /// <summary>
    /// Makes the entry of a built-in theme. No file is read for it.
    /// </summary>
    /// <param name="theme">The built-in theme.</param>
    /// <returns>The entry, whose identity, label and kind are those of the theme.</returns>
    internal static ThemeCatalogEntry ForBuiltIn(BuiltInTheme theme)
        => new(theme.Id, theme.Name, BuiltInOrigin, ThemeSource.BuiltIn, theme.Kind, FilePath: null) { BuiltIn = theme };
}
