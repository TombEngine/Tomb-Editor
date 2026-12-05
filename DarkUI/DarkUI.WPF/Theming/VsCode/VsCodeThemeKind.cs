namespace DarkUI.WPF.Theming.VsCode;

/// <summary>
/// The four theme types of VS Code. Each registered colour has one default per kind.
/// </summary>
public enum VsCodeThemeKind
{
    /// <summary>The "dark" theme type.</summary>
    Dark,

    /// <summary>The "light" theme type.</summary>
    Light,

    /// <summary>The "hcDark" theme type (high contrast dark).</summary>
    HighContrastDark,

    /// <summary>The "hcLight" theme type (high contrast light).</summary>
    HighContrastLight
}
