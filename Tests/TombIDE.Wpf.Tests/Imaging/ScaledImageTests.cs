using System.Reflection;
using System.Windows;
using System.Windows.Media.Imaging;
using TombIDE.Core.Tests.Support;
using TombIDE.Wpf.Controls;
using TombIDE.Wpf.Imaging;
using TombIDE.Wpf.Tests.Infrastructure;

namespace TombIDE.Wpf.Tests.Imaging;

/// <summary>
/// The pictures that are scaled on the CPU follow the display (plan step 8.2h, review S4): the element that draws the tile of the icon mosaic reads the scale of the display from itself,
/// not from the main window, and the previews draw again when the scale of the display changes.
/// </summary>
[TestClass]
public class ScaledImageTests
{
	[TestMethod]
	public void ThePictureHasTheDevicePixelsOfTheDisplayItIsDrawnOn()
	{
		var pixels = TestImages.Gradient(256, 256);

		BitmapSource? at100 = ScaledImage.GetBitmap(pixels, 96, new DpiScale(1, 1));
		BitmapSource? at150 = ScaledImage.GetBitmap(pixels, 96, new DpiScale(1.5, 1.5));
		BitmapSource? at200 = ScaledImage.GetBitmap(pixels, 96, new DpiScale(2, 2));

		Assert.AreEqual(96, at100?.PixelWidth);
		Assert.AreEqual(144, at150?.PixelWidth, "A display at 150 % has more device pixels for the same square.");
		Assert.AreEqual(192, at200?.PixelWidth);
		Assert.AreEqual(256, ScaledImage.GetBitmap(pixels, 96, new DpiScale(3, 3))?.PixelWidth, "A display that has as many pixels as the picture draws it as it is.");
		Assert.IsNull(ScaledImage.GetBitmap(null, 96, new DpiScale(1, 1)));
		Assert.IsNull(ScaledImage.GetBitmap(pixels, 0, new DpiScale(1, 1)));
	}

	[TestMethod]
	public void TheElementIsTheSquareItIsGivenAndDrawsAgainWhenTheScaleOfTheDisplayChanges()
	{
		WpfTestHost.Run(() =>
		{
			var image = new ScaledImage { Pixels = TestImages.Gradient(256, 256), DrawnSize = 96, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };

			_ = WpfTestHost.Render(image, 120, 120, "scaled-image");

			Assert.AreEqual(96, image.DesiredSize.Width);
			Assert.AreEqual(96, image.DesiredSize.Height);

			int drawn = image.RenderCount;

			Assert.IsTrue(drawn >= 1);

			RaiseDpiChanged(image, new DpiScale(1, 1), new DpiScale(1.5, 1.5));
			_ = WpfTestHost.Render(image, 120, 120, "scaled-image-after-dpi");

			Assert.IsTrue(image.RenderCount > drawn, "The tile was drawn again for the new display.");
		});
	}

	[TestMethod]
	public void ThePreviewOfAPictureDrawsAgainWhenTheScaleOfTheDisplayChanges()
	{
		WpfTestHost.Run(() =>
		{
			var preview = new PicturePreview { Source = RasterImageConverter.ToBitmap(TestImages.Gradient(640, 360)), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };

			_ = WpfTestHost.Render(preview, 700, 400, "picture-preview-dpi");

			int drawn = preview.RenderCount;

			Assert.IsTrue(drawn >= 1);

			RaiseDpiChanged(preview, new DpiScale(1, 1), new DpiScale(2, 2));
			_ = WpfTestHost.Render(preview, 700, 400, "picture-preview-dpi-after");

			Assert.IsTrue(preview.RenderCount > drawn, "The preview was drawn again, with bitmaps and a snap for the new display.");
		});
	}

	// The window tells the elements when it moves to another display; the test tells one element, as the window would.
	private static void RaiseDpiChanged(FrameworkElement element, DpiScale old, DpiScale now)
	{
		MethodInfo method = element.GetType().GetMethod("OnDpiChanged", BindingFlags.Instance | BindingFlags.NonPublic) ?? throw new AssertFailedException("The element does not handle a change of the display.");

		_ = method.Invoke(element, [old, now]);
	}
}
