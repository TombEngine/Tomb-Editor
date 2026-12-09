namespace TombLib.Theming.Wpf;

/// <summary>
/// How the text of a theme that draws aliased text (Classic) is rendered, the one setting "Text rendering" of an application (owner round 6, F82). A theme that draws smooth text
/// ignores it.
/// </summary>
public enum TextRenderingChoice
{
    /// <summary>Every glyph is aliased, as the theme draws it: the look of Windows XP. The default.</summary>
    Aliased,

    /// <summary>The text is anti-aliased everywhere, the way the other themes draw it.</summary>
    Smooth,

    /// <summary>The window is aliased and the text of the script editor is anti-aliased.</summary>
    SmoothInScriptEditor
}
