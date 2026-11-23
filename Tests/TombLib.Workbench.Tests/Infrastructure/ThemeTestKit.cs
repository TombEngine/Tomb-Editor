using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using DarkUI.WPF;

namespace TombLib.Workbench.Tests.Infrastructure;

/// <summary>
/// Colour arithmetic and offscreen rendering for the theme tests.
/// </summary>
internal static class ThemeTestKit
{
    public static readonly Theme[] Themes = [Theme.Dark, Theme.Black, Theme.Light, Theme.WinRoomEdit];

    /// <summary>
    /// The contrast the theme tests call readable: 3:1, the WCAG level for large text and for the parts of a control. Normal text is 4.5:1
    /// in WCAG, and the muted, error and info text tokens (and the text of a selected row) are held to 3:1 only: it is the floor that
    /// every palette meets today, so a token that drops below it is a regression. Raising the bar to 4.5:1 for normal-size text is the
    /// owner's call (decision log of the phase 4 review).
    /// </summary>
    public const double MinimumContrast = 3.0;

    /// <summary>The folder the renders of a run are written to, for a person to look at.</summary>
    public static string RenderFolder { get; } = Path.Combine(Path.GetTempPath(), "workbench-theme-renders");

    public static double ContrastRatio(Color foreground, Color background)
    {
        double first = Luminance(foreground);
        double second = Luminance(background);

        return (Math.Max(first, second) + 0.05) / (Math.Min(first, second) + 0.05);
    }

    /// <summary>Resolves a resource key to the colour its brush paints, mixing the brush opacity and alpha over a backdrop.</summary>
    public static Color Resolve(object key, Color? backdrop = null)
    {
        var brush = (SolidColorBrush)Application.Current.FindResource(key);
        double alpha = brush.Color.A / 255.0 * brush.Opacity;
        Color under = backdrop ?? Colors.Black;

        return Color.FromRgb(
            Mix(brush.Color.R, under.R, alpha),
            Mix(brush.Color.G, under.G, alpha),
            Mix(brush.Color.B, under.B, alpha));
    }

    /// <summary>Renders an element in the current theme to a bitmap and, when a name is given, to a PNG for a person to look at.</summary>
    public static BitmapSource Render(FrameworkElement element, double width, double height, string? name = null, Theme? theme = null)
    {
        element.Measure(new Size(width, height));
        element.Arrange(new Rect(0, 0, width, height));
        element.UpdateLayout();

        var bitmap = new RenderTargetBitmap((int)width, (int)height, 96, 96, PixelFormats.Pbgra32);

        bitmap.Render(element);

        if (name is not null)
            Save(bitmap, theme is null ? name : $"{theme}-{name}");

        return bitmap;
    }

    /// <summary>The greatest contrast between any pixel of a region and the colour at its corner, which is how readable ink on a background is.</summary>
    public static double InkContrast(BitmapSource bitmap, Int32Rect region)
    {
        var pixels = new byte[region.Width * region.Height * 4];

        bitmap.CopyPixels(region, pixels, region.Width * 4, 0);

        Color background = Color.FromRgb(pixels[2], pixels[1], pixels[0]);
        double best = 1.0;

        for (int i = 0; i < pixels.Length; i += 4)
            best = Math.Max(best, ContrastRatio(Color.FromRgb(pixels[i + 2], pixels[i + 1], pixels[i]), background));

        return best;
    }

    private static void Save(BitmapSource bitmap, string name)
    {
        Directory.CreateDirectory(RenderFolder);

        var encoder = new PngBitmapEncoder();

        encoder.Frames.Add(BitmapFrame.Create(bitmap));

        using FileStream stream = File.Create(Path.Combine(RenderFolder, name + ".png"));

        encoder.Save(stream);
    }

    private static byte Mix(byte top, byte under, double alpha)
        => (byte)Math.Round((top * alpha) + (under * (1.0 - alpha)));

    private static double Luminance(Color color)
        => (0.2126 * Linear(color.R)) + (0.7152 * Linear(color.G)) + (0.0722 * Linear(color.B));

    private static double Linear(byte channel)
    {
        double value = channel / 255.0;

        return value <= 0.03928 ? value / 12.92 : Math.Pow((value + 0.055) / 1.055, 2.4);
    }
}
