using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace DarkUI.WPF.Tests.Infrastructure;

/// <summary>Draws one element into a small square on a layout-rounded host, at 96 dpi or at another scale, and reads its pixels.</summary>
internal static class SquareRender
{
    /// <summary>The side of the square in device independent pixels.</summary>
    public const int Side = 24;

    /// <summary>Lays out an element in the square and draws it.</summary>
    /// <param name="element">The element, which fills the square.</param>
    /// <param name="scale">The display scale; the bitmap has <c>Side * scale</c> pixels per side.</param>
    public static BitmapSource Draw(FrameworkElement element, double scale = 1.0)
    {
        var host = new Border { Width = Side, Height = Side, Child = element, SnapsToDevicePixels = true, UseLayoutRounding = true };
        var size = new Size(Side, Side);
        int pixels = (int)Math.Round(Side * scale);

        // The scale is that of this tree only; DarkUiTestHost keeps the default of the process at 96 dpi.
        if (scale != 1.0)
            VisualTreeHelper.SetRootDpi(host, new DpiScale(scale, scale));

        host.Measure(size);
        host.Arrange(new Rect(size));
        host.UpdateLayout();

        var bitmap = new RenderTargetBitmap(pixels, pixels, 96.0 * scale, 96.0 * scale, PixelFormats.Pbgra32);

        bitmap.Render(host);

        // The element is free again, so that a test can draw it more than once.
        host.Child = null;

        return bitmap;
    }

    /// <summary>Reads the colour of one pixel of a square that <see cref="Draw"/> made at 96 dpi.</summary>
    public static Color PixelAt(BitmapSource bitmap, int x, int y)
    {
        byte[] pixels = ImageFiles.ReadPixels(bitmap);
        int index = ((y * bitmap.PixelWidth) + x) * 4;

        return Color.FromArgb(pixels[index + 3], pixels[index + 2], pixels[index + 1], pixels[index]);
    }
}
