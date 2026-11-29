using TombIDE.Core.Engines;
using TombIDE.Core.Game;
using EngineIds = TombIDE.Fixtures.EngineIds;

namespace TombIDE.Core.Tests.Game;

/// <summary>
/// The geometry of the screen shape preview (plan step 8.2b), with the cases of the Game page design: U16 for the TRX games (the pick of a version, stretch within a tenth, side bars,
/// crop), U17 for the Tomb Engine (cover) and the classic engines (stretch), and the rules of U18.
/// </summary>
[TestClass]
public class ShapePreviewTests
{
	private const double Tolerance = 1e-9;

	private static readonly ImageSize s_sixteenByNine = new(1920, 1080);

	private static ShapePicture MainPicture(ImageSize? size = null)
		=> new("legal.webp", size ?? s_sixteenByNine, ScreenShape.SixteenByNine);

	private static ShapePicture Version(ScreenShape shape, ImageSize size)
		=> new(shape.FolderName + "\\legal.webp", size, shape);

	private static void AssertRect(FractionRect expected, FractionRect actual)
	{
		Assert.AreEqual(expected.X, actual.X, Tolerance, "X");
		Assert.AreEqual(expected.Y, actual.Y, Tolerance, "Y");
		Assert.AreEqual(expected.Width, actual.Width, Tolerance, "Width");
		Assert.AreEqual(expected.Height, actual.Height, Tolerance, "Height");
	}

	[TestMethod]
	public void ATrxPictureOfSixteenByNineFillsASixteenByNineScreen()
	{
		ShapePreviewResult result = ShapePreview.Preview(ScreenFit.Smart, ScreenShape.SixteenByNine, [MainPicture()]);

		Assert.AreEqual(PreviewMode.Fills, result.Layout.Mode);
		Assert.AreEqual("legal.webp", result.Picture.Name);
		AssertRect(FractionRect.Whole, result.Layout.Source);
		AssertRect(FractionRect.Whole, result.Layout.Destination);
	}

	[TestMethod]
	public void ATrxPictureOfSixteenByNineIsCroppedAtTheSidesOnFourByThree()
	{
		ShapePreviewResult result = ShapePreview.Preview(ScreenFit.Smart, ScreenShape.FourByThree, [MainPicture()]);

		// The picture keeps its height and shows the middle: (4/3) / (16/9) = 0.75 of its width.
		Assert.AreEqual(PreviewMode.CroppedAtSides, result.Layout.Mode);
		AssertRect(new FractionRect(0.125, 0d, 0.75, 1d), result.Layout.Source);
		AssertRect(FractionRect.Whole, result.Layout.Destination);
	}

	[TestMethod]
	public void ATrxPictureOfSixteenByNineIsCroppedOnSixteenByTenBecauseItIsElevenPercentAway()
	{
		ShapePreviewResult result = ShapePreview.Preview(ScreenFit.Smart, ScreenShape.SixteenByTen, [MainPicture()]);

		Assert.AreEqual(PreviewMode.CroppedAtSides, result.Layout.Mode, "16:10 is 11 % away from 16:9: more than a tenth.");
		AssertRect(new FractionRect(0.05, 0d, 0.9, 1d), result.Layout.Source);
	}

	[TestMethod]
	public void ATrxPictureOfSixteenByNineGetsSideBarsOnTwentyOneByNine()
	{
		ShapePreviewResult result = ShapePreview.Preview(ScreenFit.Smart, ScreenShape.TwentyOneByNine, [MainPicture()]);

		// (16/9) / (21/9) = 16/21 of the width, in the middle.
		double width = 16d / 21d;

		Assert.AreEqual(PreviewMode.SideBars, result.Layout.Mode);
		AssertRect(FractionRect.Whole, result.Layout.Source);
		AssertRect(new FractionRect((1d - width) / 2d, 0d, width, 1d), result.Layout.Destination);
	}

	[TestMethod]
	public void ASixteenByTenPictureOnASixteenByNineScreenIsStretchedBecauseItIsExactlyATenthAway()
	{
		ShapePreviewResult result = ShapePreview.Preview(ScreenFit.Smart, ScreenShape.SixteenByNine, [new ShapePicture("p.png", new ImageSize(1600, 1000), ScreenShape.SixteenByNine)]);

		Assert.AreEqual(PreviewMode.Stretched, result.Layout.Mode);
		AssertRect(FractionRect.Whole, result.Layout.Destination);
	}

	[TestMethod]
	public void AFourByThreeVersionIsPickedOnAFourByThreeScreenAndFillsIt()
	{
		ShapePicture version = Version(ScreenShape.FourByThree, new ImageSize(1440, 1080));

		ShapePreviewResult result = ShapePreview.Preview(ScreenFit.Smart, ScreenShape.FourByThree, [MainPicture(), version]);

		Assert.AreSame(version, result.Picture);
		Assert.AreEqual(PreviewMode.Fills, result.Layout.Mode);
	}

	[TestMethod]
	public void TheVersionIsNotUsedOnAScreenThatIsNearerToThePicture()
	{
		ShapePicture four = Version(ScreenShape.FourByThree, new ImageSize(1440, 1080));
		ShapePicture sixteenTen = Version(ScreenShape.SixteenByTen, new ImageSize(1600, 1000));
		ShapePicture[] pictures = [MainPicture(), four, sixteenTen];

		Assert.AreSame(sixteenTen, ShapePreview.Pick(pictures, ScreenShape.SixteenByTen));
		Assert.AreSame(four, ShapePreview.Pick(pictures, ScreenShape.FourByThree));
		Assert.AreEqual("legal.webp", ShapePreview.Pick(pictures, ScreenShape.SixteenByNine).Name);
		Assert.AreEqual("legal.webp", ShapePreview.Pick(pictures, ScreenShape.TwentyOneByNine).Name, "On an ultra-wide screen the picture itself is nearest.");
	}

	[TestMethod]
	public void TheNearestVersionByRelativeErrorWinsAndTiesGoToTheFirstPicture()
	{
		// A 5:4 screen is nearer to 4:3 than to 16:9.
		ShapePicture four = Version(ScreenShape.FourByThree, new ImageSize(1440, 1080));

		Assert.AreSame(four, ShapePreview.Pick([MainPicture(), four], new ScreenShape(5, 4)));

		// Two pictures of the same rank: the first one is used.
		ShapePicture first = Version(ScreenShape.FourByThree, new ImageSize(800, 600));
		ShapePicture second = Version(ScreenShape.FourByThree, new ImageSize(1600, 1200));

		Assert.AreSame(first, ShapePreview.Pick([first, second], ScreenShape.FourByThree));
		Assert.ThrowsException<ArgumentException>(() => ShapePreview.Pick([], ScreenShape.FourByThree));
	}

	[TestMethod]
	public void TheShapeOfAVersionIsItsPixelsAndItsRankIsItsFolder()
	{
		// A version in the folder 4x3 that is 1500 x 1000 (3:2) is picked as 4:3 and drawn as the 3:2 picture that it is: 1.5 / 1.333 is 12.5 % away, so it is more than a tenth and it is cropped.
		ShapePicture odd = Version(ScreenShape.FourByThree, new ImageSize(1500, 1000));

		ShapePreviewResult result = ShapePreview.Preview(ScreenFit.Smart, ScreenShape.FourByThree, [MainPicture(), odd]);

		Assert.AreSame(odd, result.Picture);
		Assert.AreEqual(PreviewMode.CroppedAtSides, result.Layout.Mode, "The real shape is drawn, and it is wider than the screen.");
	}

	[TestMethod]
	public void TheTombEngineCoversTheScreenAndCropsTheTopAndBottomOnAWiderScreen()
	{
		ShapePreviewResult result = ShapePreview.Preview(ScreenFit.Cover, ScreenShape.TwentyOneByNine, [MainPicture()]);

		// The screen is wider: the picture fills the width and shows (16/9) / (21/9) = 16/21 of its height.
		double height = 16d / 21d;

		Assert.AreEqual(PreviewMode.CroppedAtTopAndBottom, result.Layout.Mode);
		AssertRect(new FractionRect(0d, (1d - height) / 2d, 1d, height), result.Layout.Source);
		AssertRect(FractionRect.Whole, result.Layout.Destination);
	}

	[TestMethod]
	public void TheTombEngineCropsTheSidesOnANarrowerScreenAndNeverLetterboxes()
	{
		ShapePreviewResult result = ShapePreview.Preview(ScreenFit.Cover, ScreenShape.FourByThree, [MainPicture()]);

		Assert.AreEqual(PreviewMode.CroppedAtSides, result.Layout.Mode);
		AssertRect(new FractionRect(0.125, 0d, 0.75, 1d), result.Layout.Source);
		AssertRect(FractionRect.Whole, result.Layout.Destination);

		foreach (ScreenShape screen in ScreenShape.Standard)
		{
			ShapePreviewResult each = ShapePreview.Preview(ScreenFit.Cover, screen, [MainPicture()]);

			Assert.AreNotEqual(PreviewMode.SideBars, each.Layout.Mode, screen.Name);
			AssertRect(FractionRect.Whole, each.Layout.Destination);
		}
	}

	[TestMethod]
	public void TheClassicEnginesStretchTheLoadingScreenToAnyScreen()
	{
		ShapePicture template = new("load.bmp", new ImageSize(640, 480), ScreenShape.FourByThree);

		ShapePreviewResult wide = ShapePreview.Preview(ScreenFit.Stretch, ScreenShape.SixteenByNine, [template]);
		ShapePreviewResult same = ShapePreview.Preview(ScreenFit.Stretch, ScreenShape.FourByThree, [template]);

		Assert.AreEqual(PreviewMode.Stretched, wide.Layout.Mode, "The caption says that it is stretched.");
		AssertRect(FractionRect.Whole, wide.Layout.Source);
		AssertRect(FractionRect.Whole, wide.Layout.Destination);
		Assert.AreEqual(PreviewMode.Fills, same.Layout.Mode, "No caption where nothing is changed.");
	}

	[TestMethod]
	public void ALogoHasNoLayoutOfItsOwn()
		=> Assert.AreEqual(PreviewMode.Fills, ShapePreview.Layout(ScreenFit.None, 16d / 9d, 2d).Mode);

	[TestMethod]
	public void TheSlotsOfTheEnginesGiveTheRulesThatThePreviewUses()
	{
		ImageSlot legal = EngineCatalog.BuiltIn.Get(EngineIds.Tr1x).Images.Find("legal-screen")!;
		ImageSlot loading = EngineCatalog.BuiltIn.Get(EngineIds.Ten).Images.Find("loading-screen")!;

		ShapePreviewResult trx = ShapePreview.Preview(legal.Fit, ScreenShape.FourByThree, [new ShapePicture("legal.webp", s_sixteenByNine, legal.ShapeVersions!.PictureShape)]);
		ShapePreviewResult ten = ShapePreview.Preview(loading.Fit, ScreenShape.FourByThree, [new ShapePicture("loading.png", s_sixteenByNine, ScreenShape.SixteenByNine)]);

		Assert.AreEqual(PreviewMode.CroppedAtSides, trx.Layout.Mode);
		Assert.AreEqual(PreviewMode.CroppedAtSides, ten.Layout.Mode);
	}
}
