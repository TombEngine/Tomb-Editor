using System.Windows.Media;

namespace DarkUI.WPF.Theming;

/// <summary>How a theme asks WPF to render text: the <c>textRendering</c> member of the top-level <c>darkui</c> object of a theme file.</summary>
public enum ThemeTextRendering
{
    /// <summary>The WPF default: ClearType where the surface allows it, else grayscale. Today's behaviour of every theme but Classic.</summary>
    Auto,

    /// <summary>Anti-aliased with grey levels only.</summary>
    Grayscale,

    /// <summary>Anti-aliased with the sub-pixel colour fringes of ClearType.</summary>
    ClearType,

    /// <summary>Not anti-aliased: every pixel of a glyph is fully on or fully off, as in Windows XP. It goes with <see cref="TextFormattingMode.Display"/>.</summary>
    Aliased
}

/// <summary>The names and WPF values of <see cref="ThemeTextRendering"/>.</summary>
public static class ThemeTextRenderingExtensions
{
    /// <summary>The name of the <c>darkui</c> member that holds the setting.</summary>
    public const string MemberName = "textRendering";

    /// <summary>Gets the WPF <see cref="TextRenderingMode"/> of a setting.</summary>
    public static TextRenderingMode ToRenderingMode(this ThemeTextRendering rendering)
        => rendering switch
        {
            ThemeTextRendering.Grayscale => TextRenderingMode.Grayscale,
            ThemeTextRendering.ClearType => TextRenderingMode.ClearType,
            ThemeTextRendering.Aliased => TextRenderingMode.Aliased,
            _ => TextRenderingMode.Auto
        };

    /// <summary>Gets the WPF <see cref="TextFormattingMode"/> of a setting: <c>Display</c> (glyphs snapped to the pixel grid) for aliased text, <c>Ideal</c> otherwise.</summary>
    public static TextFormattingMode ToFormattingMode(this ThemeTextRendering rendering)
        => rendering is ThemeTextRendering.Aliased ? TextFormattingMode.Display : TextFormattingMode.Ideal;

    /// <summary>Gets the name of a setting as a theme file writes it: <c>auto</c>, <c>grayscale</c>, <c>cleartype</c> or <c>aliased</c>.</summary>
    public static string ToThemeValue(this ThemeTextRendering rendering)
        => rendering switch
        {
            ThemeTextRendering.Grayscale => "grayscale",
            ThemeTextRendering.ClearType => "cleartype",
            ThemeTextRendering.Aliased => "aliased",
            _ => "auto"
        };

    /// <summary>Parses the value of the <c>textRendering</c> member, ignoring case.</summary>
    /// <param name="text">The text of the value.</param>
    /// <param name="rendering">The setting, or <see cref="ThemeTextRendering.Auto"/> when the text is not one of the four names.</param>
    /// <returns><see langword="true"/> when the text names a setting.</returns>
    public static bool TryParse(string? text, out ThemeTextRendering rendering)
    {
        rendering = ThemeTextRendering.Auto;

        switch (text?.ToLowerInvariant())
        {
            case "auto":
                return true;

            case "grayscale":
                rendering = ThemeTextRendering.Grayscale;

                return true;

            case "cleartype":
                rendering = ThemeTextRendering.ClearType;

                return true;

            case "aliased":
                rendering = ThemeTextRendering.Aliased;

                return true;

            default:
                return false;
        }
    }
}
