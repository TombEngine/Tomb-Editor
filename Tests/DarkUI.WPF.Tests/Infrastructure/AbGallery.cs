using System.IO;
using System.Windows.Media.Imaging;

namespace DarkUI.WPF.Tests.Infrastructure;

/// <summary>
/// The gallery of the Dark A/B render (plan, section 3.3): every primitive in every state, with text, drawn offscreen. Text rendering
/// differs between machines, so the image is never a committed golden: it is drawn twice on one machine, once from the baseline commit and
/// once from the change, and the two files must be byte-identical (<c>Compare-DarkRender.ps1</c>).
/// </summary>
internal static class AbGallery
{
    /// <summary>The themes that are rendered when none is asked for: the plan's hard rule is about Dark.</summary>
    public static readonly Theme[] DefaultThemes = [Theme.Dark];

    /// <summary>Draws the gallery on a theme.</summary>
    public static BitmapSource Render(Theme theme)
        => DarkUiTestHost.Run(() =>
        {
            try
            {
                ThemeManager.Apply(theme);

                return PixelSheet.Draw(PixelMode.WithText).Image;
            }
            finally
            {
                ThemeManager.Apply(Theme.Dark);
            }
        });

    /// <summary>Draws the gallery on each theme and writes <c>&lt;theme&gt;.png</c> into a folder.</summary>
    /// <returns>The paths of the written files.</returns>
    public static IReadOnlyList<string> RenderTo(string folder, IEnumerable<Theme> themes)
    {
        var paths = new List<string>();

        foreach (Theme theme in themes)
        {
            string path = Path.Combine(folder, theme + ".png");

            ImageFiles.SavePng(Render(theme), path);
            paths.Add(path);
        }

        return paths;
    }
}
