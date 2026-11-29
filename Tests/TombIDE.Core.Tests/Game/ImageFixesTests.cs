using Nickelony.Toolkit.NativeIcons;
using TombIDE.Core.Engines;
using TombIDE.Core.Game;
using TombIDE.Core.Tests.Support;

namespace TombIDE.Core.Tests.Game;

/// <summary>
/// The fixes of a picture (plan step 8.2b): none makes a picture larger, none changes the picture it is given, and the crop of a version is the middle of it.
/// </summary>
[TestClass]
public class ImageFixesTests
{
	[TestMethod]
	public void AFitScalesALargePictureDownAndCentresItOnTheCanvas()
	{
		RasterImage picture = TestImages.Solid(1000, 250, 200, 0, 0);

		RasterImage fitted = ImageFixes.Fit(picture, 512, 256, transparentFill: true);

		Assert.AreEqual(512, fitted.Width);
		Assert.AreEqual(256, fitted.Height);
		Assert.AreEqual(0, TestImages.Pixel(fitted, 256, 5).A, "The bar above is transparent: the picture is 512 x 128, in the middle.");
		Assert.AreEqual((byte)255, TestImages.Pixel(fitted, 256, 128).A);
		Assert.AreEqual((byte)200, TestImages.Pixel(fitted, 256, 128).R);
		Assert.AreEqual(0, TestImages.Pixel(fitted, 256, 250).A);
	}

	[TestMethod]
	public void AFitOfAPictureThatIsSmallerThanTheCanvasDoesNotScaleItUp()
	{
		RasterImage picture = TestImages.Solid(100, 50, 0, 200, 0);

		RasterImage fitted = ImageFixes.Fit(picture, 512, 256, transparentFill: false);

		Assert.AreEqual(512, fitted.Width);
		Assert.AreEqual((byte)255, TestImages.Pixel(fitted, 0, 0).A, "The fill is black and opaque when it is not transparent.");
		Assert.AreEqual((byte)0, TestImages.Pixel(fitted, 0, 0).G);
		Assert.AreEqual((byte)200, TestImages.Pixel(fitted, 256, 128).G);
		Assert.AreEqual((byte)200, TestImages.Pixel(fitted, 256 - 49, 128 - 24).G, "The picture is 100 x 50 in the middle: its corner is there.");
		Assert.AreEqual((byte)0, TestImages.Pixel(fitted, 256 - 52, 128).G, "And nothing is 100 pixels wide and more.");
	}

	[TestMethod]
	public void AFillCropsTheMiddleToTheShapeOfTheSizeAndScalesItDown()
	{
		RasterImage picture = TestImages.Gradient(1000, 1000);

		RasterImage filled = ImageFixes.Fill(picture, 512, 256);

		Assert.AreEqual(512, filled.Width);
		Assert.AreEqual(256, filled.Height);

		// The middle band of 1000 x 500 of the picture: the top row of the result is the row 250 of the picture, a quarter of the way down.
		Assert.IsTrue(Math.Abs(TestImages.Pixel(filled, 100, 0).G - 63) <= 2, "The top of the result is a quarter down the picture.");
		Assert.IsTrue(Math.Abs(TestImages.Pixel(filled, 100, 255).G - 191) <= 2);
	}

	[TestMethod]
	public void AFillOfAPictureThatIsTooSmallOnlyCropsIt()
	{
		RasterImage filled = ImageFixes.Fill(TestImages.Gradient(100, 100), 512, 256);

		Assert.AreEqual(100, filled.Width);
		Assert.AreEqual(50, filled.Height, "The shape of the size, and no pixel more than the picture has.");
	}

	[TestMethod]
	public void AResizeScalesAPictureOfTheShapeDown()
	{
		RasterImage resized = ImageFixes.Resize(TestImages.Solid(1536, 768, 1, 2, 3), 768, 384);

		Assert.AreEqual(768, resized.Width);
		Assert.AreEqual(384, resized.Height);
		Assert.AreSame(resized, ImageFixes.Resize(resized, 768, 384), "A picture that has the size is not made again.");
	}

	[TestMethod]
	public void RoundingTheAlphaMakesEveryPixelTransparentOrOpaqueAtTheHalf()
	{
		RasterImage picture = TestImages.Solid(4, 1, 9, 9, 9, 127);

		picture = TestImages.With(picture, 1, 0, 9, 9, 9, 128);
		picture = TestImages.With(picture, 2, 0, 9, 9, 9, 255);
		picture = TestImages.With(picture, 3, 0, 9, 9, 9, 0);

		RasterImage rounded = ImageFixes.RoundAlpha(picture);

		CollectionAssert.AreEqual(new byte[] { 0, 255, 255, 0 }, Enumerable.Range(0, 4).Select(x => TestImages.Pixel(rounded, x, 0).A).ToArray());
		Assert.AreEqual((byte)9, TestImages.Pixel(rounded, 0, 0).R, "The colours stay.");
	}

	[TestMethod]
	public void ACropToAShapeKeepsTheMiddleAndNeverScales()
	{
		RasterImage picture = TestImages.Gradient(160, 90);

		RasterImage cropped = ImageFixes.CropToShape(picture, ScreenShape.FourByThree);

		Assert.AreEqual(120, cropped.Width);
		Assert.AreEqual(90, cropped.Height);
		Assert.AreEqual(TestImages.Pixel(picture, 20, 10), TestImages.Pixel(cropped, 0, 10), "The left edge of the result is 20 pixels into the picture.");

		RasterImage tall = ImageFixes.CropToShape(TestImages.Gradient(90, 160), ScreenShape.SixteenByNine);

		Assert.AreEqual(90, tall.Width);
		Assert.AreEqual(51, tall.Height, "A picture that is too tall loses its top and bottom.");
	}

	[TestMethod]
	public void ACropOfAPictureThatHasTheShapeIsThePictureItself()
	{
		RasterImage picture = TestImages.Gradient(160, 90);

		Assert.AreSame(picture, ImageFixes.CropToShape(picture, ScreenShape.SixteenByNine));
	}

	[TestMethod]
	public void BlackBecomesTransparentAndTheOtherColoursStay()
	{
		RasterImage picture = TestImages.With(TestImages.Solid(2, 1, 0, 0, 0), 1, 0, 1, 0, 0, 255);

		RasterImage keyed = ImageFixes.BlackToTransparent(picture);

		Assert.AreEqual(0, TestImages.Pixel(keyed, 0, 0).A);
		Assert.AreEqual((byte)255, TestImages.Pixel(keyed, 1, 0).A, "A colour that is almost black is a colour.");
	}

	[TestMethod]
	public void AFixLeavesThePictureItWasGivenAsItWas()
	{
		RasterImage picture = TestImages.Gradient(64, 64, alpha: 100);
		byte[] before = picture.Pixels.ToArray();

		_ = ImageFixes.RoundAlpha(picture);
		_ = ImageFixes.Fit(picture, 32, 16, transparentFill: true);
		_ = ImageFixes.Fill(picture, 32, 16);
		_ = ImageFixes.CropToShape(picture, ScreenShape.SixteenByNine);

		CollectionAssert.AreEqual(before, picture.Pixels.ToArray());
	}
}
