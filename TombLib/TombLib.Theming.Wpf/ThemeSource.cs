namespace TombLib.Theming.Wpf;

/// <summary>
/// Where a theme of the catalog comes from.
/// </summary>
public enum ThemeSource
{
    /// <summary>A theme that DarkUI.WPF ships inside its assembly (Dark, Light, Black, Classic and Dark (Original)).</summary>
    BuiltIn,

    /// <summary>A theme file that the application ships in its bundled themes folder, listed in the manifest <c>themes.json</c>.</summary>
    Bundled,

    /// <summary>A theme file or extension that the user dropped into the themes folder.</summary>
    User
}
