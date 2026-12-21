using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using TestSupport;
using TombEditor.Controls;
using TombEditor.Tests.Surfaces;

namespace TombEditor.Tests.Controls;

[TestClass]
public class WpfTextureMapViewTests
{
    [TestMethod]
    public void MissingTextureMessageStaysInsideNarrowPanelsAfterResize()
    {
        StaUiThread.Run(() =>
        {
            using var rig = SurfaceRig.Create();
            var view = new MissingTextureView { Background = Brushes.Black, Foreground = Brushes.White };

            foreach (int width in new[] { 284, 160, 480 })
            {
                const int height = 180;
                var size = new Size(width, height);
                view.Measure(size);
                view.Arrange(new Rect(size));
                var bitmap = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
                bitmap.Render(view);
                var pixels = new int[width * height];
                bitmap.CopyPixels(pixels, width * sizeof(int), 0);
                var ink = Enumerable.Range(0, pixels.Length).Where(i => (pixels[i] & 0xFFFFFF) != 0).ToArray();
                Assert.IsTrue(ink.Length > 0);
                Assert.IsTrue(ink.All(i => i % width > 0 && i % width < width - 1));
                Assert.IsTrue(ink.All(i => i / width > 0 && i / width < height - 1));
            }
        });
    }

    private sealed class MissingTextureView : WpfTextureMapView
    {
        protected override string GetMissingTextureMessage() =>
            "Texture file 'default' was not found!\nClick here to choose a replacement.\n\nPath: " + new string('M', 100);
    }
}
