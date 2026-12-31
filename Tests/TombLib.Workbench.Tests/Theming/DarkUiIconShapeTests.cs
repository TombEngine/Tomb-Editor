using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using TombLib.Icons;
using TombLib.Workbench.Tests.Infrastructure;

namespace TombLib.Workbench.Tests.Theming;

/// <summary>
/// DarkUI holds copies of a few icons of the applications, as it references no library with icons. Each copy draws the pixels of the SVG file that it was taken from,
/// so a new drawing of the application's icon must be copied to <c>Dictionaries/PathDefinitions.xaml</c> too.
/// </summary>
[TestClass]
public class DarkUiIconShapeTests
{
    private const double BoxSize = 16.0;

    [TestMethod]
    [DataRow("SearchGlyph", "General/search", true)]
    [DataRow("CloseMark", "General/close", true)]
    [DataRow("SeverityInfoGlyph", "General/severity-info", false)]
    [DataRow("SeverityWarningGlyph", "General/severity-warning", false)]
    [DataRow("SeverityErrorGlyph", "General/severity-error", false)]
    public void ACopiedShape_DrawsThePixelsOfItsSvgFile(string name, string icon, bool isLine) => WpfTestHost.Run(() =>
    {
        foreach (double scale in new[] { 1.0, 1.25, 1.5, 2.0, 4.0 })
        {
            var copy = new Path { Width = BoxSize, Height = BoxSize };

            copy.SetResourceReference(Path.DataProperty, name);

            if (isLine)
            {
                copy.SetResourceReference(FrameworkElement.StyleProperty, "LineIcon");
                copy.Stroke = Brushes.White;
            }
            else
            {
                copy.Fill = Brushes.White;
            }

            byte[] expected = ReadAlpha(new Image { Source = IconSources.LoadUninverted(icon), Width = BoxSize, Height = BoxSize }, scale);
            byte[] actual = ReadAlpha(copy, scale);

            Assert.IsTrue(expected.Count(static alpha => alpha > 0) > 20, icon + " draws something.");

            // The file draws the ring and the handle of the search icon one after the other and the copy draws one shape, so the few pixels where they meet differ a little.
            int meeting = name == "SearchGlyph" ? 6 : 0;
            int[] differences = [.. expected.Zip(actual, static (a, b) => Math.Abs(a - b)).Where(static difference => difference > 0)];

            Assert.IsTrue(differences.Length <= meeting && differences.All(static difference => difference < 32), $"{name} differs from {icon}.svg in {differences.Length} pixels at the scale {scale}.");
        }
    });

    private static byte[] ReadAlpha(FrameworkElement element, double scale)
    {
        // The place of the icon in a tool button of 24 by 24 with its border.
        var host = new Border { Width = 24.0, Height = 24.0, BorderThickness = new Thickness(1.0), Child = element, UseLayoutRounding = true, SnapsToDevicePixels = true };
        var size = new Size(24.0, 24.0);

        element.HorizontalAlignment = HorizontalAlignment.Center;
        element.VerticalAlignment = VerticalAlignment.Center;
        VisualTreeHelper.SetRootDpi(host, new DpiScale(scale, scale));
        host.Measure(size);
        host.Arrange(new Rect(size));
        host.UpdateLayout();

        var bitmap = new RenderTargetBitmap((int)(24.0 * scale), (int)(24.0 * scale), 96.0 * scale, 96.0 * scale, PixelFormats.Pbgra32);

        bitmap.Render(host);

        var pixels = new byte[bitmap.PixelWidth * bitmap.PixelHeight * 4];

        bitmap.CopyPixels(pixels, bitmap.PixelWidth * 4, 0);

        return [.. pixels.Where(static (_, index) => index % 4 == 3)];
    }
}
