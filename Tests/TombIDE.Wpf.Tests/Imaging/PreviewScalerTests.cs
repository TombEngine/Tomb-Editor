using Nickelony.Toolkit.NativeIcons;
using System.Diagnostics;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using TombIDE.Core.Tests.Support;
using TombIDE.Wpf.Imaging;
using TombIDE.Wpf.Tests.Infrastructure;

namespace TombIDE.Wpf.Tests.Imaging;

/// <summary>
/// The scaling of the previews on the CPU (owner report 2026-11-29: the previews were pixelated): the pixel size of the destination and the key of the cache, no enlarging, the cache, and what the
/// result looks like.
/// </summary>
[TestClass]
public class PreviewScalerTests
{
	[TestMethod]
	public void ThePixelSizeIsTheDestinationInDevicePixels()
	{
		PreviewScaleKey? key = PreviewScaler.GetKey(1920, 1080, null, 384, 216, 1, 1);

		Assert.AreEqual(new PreviewScaleKey(0, 0, 1920, 1080, 384, 216), key);
		Assert.AreEqual(new PreviewScaleKey(0, 0, 1920, 1080, 576, 324), PreviewScaler.GetKey(1920, 1080, null, 384, 216, 1.5, 1.5), "At 150 % the same frame has more device pixels.");
	}

	[TestMethod]
	public void ACropIsCutInThePixelsOfThePictureBeforeItIsScaled()
	{
		// The centre half of a 1920 x 1080 picture (a crop of the sides) into a square of 216 px.
		PreviewScaleKey? key = PreviewScaler.GetKey(1920, 1080, new Rect(0.25, 0, 0.5, 1), 216, 216, 1, 1);

		Assert.AreEqual(new PreviewScaleKey(480, 0, 960, 1080, 216, 216), key);
	}

	[TestMethod]
	public void NothingIsEnlargedAndAPictureThatIsNotLargerInBothDirectionsIsLeftToWpf()
	{
		Assert.IsNull(PreviewScaler.GetKey(320, 180, null, 384, 216, 1, 1), "A small picture is enlarged by WPF with its own filter.");
		Assert.IsNull(PreviewScaler.GetKey(384, 216, null, 384, 216, 1, 1), "A picture that fits exactly is drawn as it is.");
		Assert.IsNull(PreviewScaler.GetKey(600, 100, null, 384, 216, 1, 1), "Larger across but smaller down: not scaled here.");
		Assert.IsNull(PreviewScaler.GetKey(0, 0, null, 384, 216, 1, 1));
		Assert.IsNull(PreviewScaler.GetKey(1920, 1080, null, 0, 216, 1, 1), "No destination, nothing to draw.");
		Assert.IsNotNull(PreviewScaler.GetKey(640, 480, null, 384, 216, 1, 1), "A 4:3 bitmap stretched into a 16:9 frame is shrunk in both directions.");
	}

	[TestMethod]
	public void ASizeIsScaledOnceAndKeptForTheRedrawsOfAChangeOfTheme()
	{
		RasterImage picture = TestImages.Gradient(1920, 1080, blue: 90);
		PreviewScaleKey key = PreviewScaler.GetKey(1920, 1080, null, 384, 216, 1, 1)!.Value;

		BitmapSource first = WpfTestHost.Run(() => PreviewScaler.GetScaled(picture, key));
		BitmapSource second = WpfTestHost.Run(() => PreviewScaler.GetScaled(picture, key));

		Assert.AreSame(first, second, "The same picture at the same size is not scaled again.");
		Assert.AreEqual(384, first.PixelWidth);
		Assert.AreEqual(216, first.PixelHeight, "It has exactly the device pixels of the frame, so it is drawn 1:1.");
		Assert.IsTrue(first.IsFrozen);
		Assert.AreNotSame(first, WpfTestHost.Run(() => PreviewScaler.GetScaled(picture, PreviewScaler.GetKey(1920, 1080, null, 200, 112, 1, 1)!.Value)), "Another size is another bitmap.");
	}

	[TestMethod]
	public void AShrunkPictureIsAveragedAndNotPicked()
	{
		// One-pixel stripes of black and white: nearest neighbour gives black or white, an area filter gives the grey in between.
		byte[] pixels = new byte[1920 * 1080 * 4];

		for (int y = 0; y < 1080; y++)
		{
			for (int x = 0; x < 1920; x++)
			{
				byte value = (byte)(x % 2 == 0 ? 0 : 255);
				int at = ((y * 1920) + x) * 4;

				pixels[at] = value;
				pixels[at + 1] = value;
				pixels[at + 2] = value;
				pixels[at + 3] = 255;
			}
		}

		var picture = new RasterImage(1920, 1080, pixels);
		BitmapSource scaled = WpfTestHost.Run(() => PreviewScaler.GetScaled(picture, PreviewScaler.GetKey(1920, 1080, null, 384, 216, 1, 1)!.Value));
		byte[] pixel = new byte[4];

		new FormatConvertedBitmap(scaled, PixelFormats.Bgra32, null, 0).CopyPixels(new Int32Rect(100, 100, 1, 1), pixel, 4, 0);

		Assert.IsTrue(pixel[0] is > 60 and < 230, "The stripes are blended, not picked: " + pixel[0]);
	}

	[TestMethod]
	public void TheCostOfScalingAFullHdAndAnUltraHdPictureIsMeasured()
	{
		foreach ((int width, int height) in new[] { (1920, 1080), (3840, 2160) })
		{
			RasterImage picture = TestImages.Gradient(width, height, blue: 40);
			PreviewScaleKey key = PreviewScaler.GetKey(width, height, null, 384, 216, 1, 1)!.Value;
			var watch = Stopwatch.StartNew();

			_ = WpfTestHost.Run(() => PreviewScaler.GetScaled(picture, key));

			Console.WriteLine($"{width} x {height} to 384 x 216: {watch.ElapsedMilliseconds} ms");

			Assert.IsTrue(watch.ElapsedMilliseconds < 2000, "Scaling took " + watch.ElapsedMilliseconds + " ms.");
		}
	}
}
