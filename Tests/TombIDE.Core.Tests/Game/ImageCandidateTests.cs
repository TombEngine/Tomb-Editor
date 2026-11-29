using Nickelony.Toolkit.NativeIcons;
using TombIDE.Core.Engines;
using TombIDE.Core.Game;
using TombIDE.Core.Tests.Support;
using EngineIds = TombIDE.Fixtures.EngineIds;

namespace TombIDE.Core.Tests.Game;

/// <summary>
/// The check of a picture that the user chose for a slot (plan step 8.2b, rules U05): a picture that fits is used as it is or converted without asking; one that does not shows its problems
/// with their fixes; the file of the user is never changed.
/// </summary>
[TestClass]
public class ImageCandidateTests
{
	private static readonly ImageDecoder s_decoder = new();

	private static ImageSlot Slot(string engine, string id)
		=> EngineCatalog.BuiltIn.Get(engine).Images.Find(id) ?? throw new AssertFailedException(engine + " " + id);

	private static ImageCandidate Candidate(ImageSlot slot, string name, byte[] bytes, ImageCheckContext? context = null)
		=> ImageCandidate.Create(slot, name, bytes, s_decoder, context);

	// The splash screen of a launcher: three sizes of 2:1, a bitmap, and the choice between bars and a crop.
	private static ImageSlot SplashLikeSlot() => new()
	{
		Id = "splash",
		LabelKey = "Game.Splash",
		Locator = new FixedFileLocator("splash.bmp"),
		Rules = new()
		{
			NativeExtensions = [".bmp"],
			AcceptedExtensions = [".bmp", ".png", ".jpg", ".jpeg"],
			ConvertTo = ImageConversion.Bitmap24,
			AllowedSizes = [new ImageSize(512, 256), new ImageSize(768, 384), new ImageSize(1024, 512)],
			OffersFill = true
		}
	};

	[TestMethod]
	public void ABitmapOfTheRightDepthForALoadingScreenIsCopiedAsItIs()
	{
		ImageSlot slot = Slot(EngineIds.Trng, "loading-screen");
		byte[] bytes = TestImages.Bitmap24(TestImages.Gradient(640, 480));

		ImageCandidate candidate = Candidate(slot, "mine.bmp", bytes);
		ImageOutput output = candidate.Render(".bmp");

		Assert.IsTrue(candidate.IsReady);
		Assert.IsTrue(output.IsCopy);
		Assert.AreEqual(".bmp", output.Extension);
		CollectionAssert.AreEqual(bytes, output.Bytes, "The file of the user is written byte for byte.");
	}

	[TestMethod]
	[DataRow("png")]
	[DataRow("jpg")]
	[DataRow("bmp32")]
	public void APictureOfAnotherTypeOrDepthBecomesA24BitBitmapWithoutAsking(string kind)
	{
		ImageSlot slot = Slot(EngineIds.Trle, "loading-screen");
		RasterImage picture = TestImages.Gradient(320, 200);
		byte[] bytes = kind switch
		{
			"png" => TestImages.Png(picture),
			"jpg" => TestImages.Jpeg(picture),
			_ => TestImages.Bitmap32WithoutAlpha(picture)
		};

		ImageCandidate candidate = Candidate(slot, "mine." + kind, bytes);
		ImageOutput output = candidate.Render(".bmp");

		Assert.IsTrue(candidate.IsReady, "It is no problem: the conversion is made without asking.");
		Assert.IsFalse(output.IsCopy);
		Assert.AreEqual(24, BitConverter.ToInt16(output.Bytes, 28));
		Assert.AreEqual(320, s_decoder.Decode(output.Bytes).Width);
	}

	[TestMethod]
	public void ALoadingScreenOfAnySizeHasNoProblem()
	{
		ImageSlot slot = Slot(EngineIds.Trng, "loading-screen");

		Assert.IsTrue(Candidate(slot, "tiny.png", TestImages.Png(TestImages.Gradient(3, 2))).IsReady);
		Assert.IsTrue(Candidate(slot, "huge.png", TestImages.Png(TestImages.Gradient(3000, 1000))).IsReady);
	}

	[TestMethod]
	public void AFileThatIsNoPictureIsUnreadableAndHasNoFix()
	{
		ImageCandidate candidate = Candidate(Slot(EngineIds.Trng, "loading-screen"), "notes.txt", "hello"u8.ToArray());

		Assert.IsTrue(candidate.IsUnreadable);
		Assert.IsFalse(candidate.IsReady);
		Assert.AreEqual(ImageProblemKind.Unreadable, candidate.Problems.Single().Kind);
		Assert.IsFalse(candidate.Problems.Single().HasFix);
		Assert.ThrowsException<InvalidOperationException>(() => candidate.Render());
		Assert.ThrowsException<InvalidOperationException>(() => candidate.ApplyFix(ImageFixKind.Fit));
	}

	[TestMethod]
	public void ALogoOfTheRightSizeHasNoProblemAndAnyOtherSizeHasTheFitFix()
	{
		ImageSlot slot = Slot(EngineIds.Trng, "title-logo");

		Assert.IsTrue(Candidate(slot, "logo.png", TestImages.Png(TestImages.Solid(512, 256, 9, 9, 9))).IsReady);

		ImageCandidate wrong = Candidate(slot, "logo.png", TestImages.Png(TestImages.Solid(1024, 600, 9, 9, 9)));
		ImageProblem problem = wrong.Problems.Single();

		Assert.AreEqual(ImageProblemKind.Size, problem.Kind);
		Assert.AreEqual(new ImageSize(1024, 600), problem.Actual);
		CollectionAssert.AreEqual(new[] { new ImageSize(512, 256) }, problem.Expected.ToArray());
		CollectionAssert.AreEqual(new[] { ImageFixKind.Fit }, problem.Fixes.ToArray(), "A logo is fitted; it is never cropped or enlarged.");

		ImageCandidate fixedCandidate = wrong.ApplyFix(ImageFixKind.Fit);

		Assert.IsTrue(fixedCandidate.IsReady);
		Assert.AreEqual(512, fixedCandidate.Pixels?.Width);
		Assert.AreEqual(256, fixedCandidate.Pixels?.Height);
		Assert.AreEqual(0, TestImages.Pixel(fixedCandidate.Pixels!, 0, 0).A, "The logo is fitted on a transparent canvas.");
		Assert.AreEqual(1024, wrong.Source?.Width, "The picture that was read is as it was.");
	}

	[TestMethod]
	public void ALogoWithBlendedPixelsNeedsTheAlphaRoundedAndALogoOfBothProblemsGetsBothFixes()
	{
		ImageSlot slot = Slot(EngineIds.Trng, "title-logo");
		RasterImage picture = TestImages.Solid(800, 400, 50, 60, 70, 140);

		ImageCandidate candidate = Candidate(slot, "logo.png", TestImages.Png(picture));

		CollectionAssert.AreEquivalent(new[] { ImageProblemKind.Size, ImageProblemKind.PartialAlpha }, candidate.Problems.Select(static problem => problem.Kind).ToArray());

		ImageCandidate fixedCandidate = candidate.ApplyDefaultFixes();

		Assert.IsTrue(fixedCandidate.IsReady, "Fix Both and Use.");
		CollectionAssert.AreEquivalent(new[] { ImageFixKind.Fit, ImageFixKind.RoundAlpha }, fixedCandidate.AppliedFixes.ToArray());
		Assert.IsTrue(ImageInspector.Inspect(new DecodedImage(fixedCandidate.Pixels!, ImageFileFormat.Png, 32, true)).Alpha.Partial == 0);
		Assert.AreEqual(UkLogoPak.RawSize, fixedCandidate.RenderRaw().Length);
	}

	[TestMethod]
	public void ABitmapLogoGetsTheNoteThatBlackIsTransparentAndItsBlackBecomesTransparent()
	{
		ImageSlot slot = Slot(EngineIds.Trng, "title-logo");
		RasterImage picture = TestImages.With(TestImages.Solid(512, 256, 0, 0, 0), 10, 10, 200, 200, 200, 255);
		picture = TestImages.With(picture, 20, 20, 3, 3, 3, 255);

		ImageCandidate candidate = Candidate(slot, "logo.bmp", TestImages.Bitmap24(picture));

		Assert.IsTrue(candidate.IsReady, "The note is not a problem.");
		CollectionAssert.AreEqual(new[] { ImageNote.BlackIsTransparent }, candidate.Notes.ToArray());
		Assert.AreEqual(0, TestImages.Pixel(candidate.Pixels!, 0, 0).A, "Black is not drawn.");
		Assert.AreEqual((byte)255, TestImages.Pixel(candidate.Pixels!, 20, 20).A, "A colour that is almost black is a colour.");

		byte[] raw = candidate.RenderRaw();

		Assert.AreEqual((byte)0, raw[0]);
		Assert.AreEqual((byte)3, raw[(20 * 512 + 20) * 3]);
	}

	[TestMethod]
	public void APngLogoHasNoNoteAndItsBlackOpaquePixelsAreMadeNearlyBlackSoThatTheyAreDrawn()
	{
		ImageSlot slot = Slot(EngineIds.Trng, "title-logo");
		RasterImage picture = TestImages.With(TestImages.Solid(512, 256, 0, 0, 0, 0), 5, 5, 0, 0, 0, 255);

		ImageCandidate candidate = Candidate(slot, "logo.png", TestImages.Png(picture));
		byte[] raw = candidate.RenderRaw();

		Assert.AreEqual(0, candidate.Notes.Count);
		Assert.AreEqual((byte)0, raw[0], "Transparent is black.");
		Assert.AreEqual((byte)1, raw[(5 * 512 + 5) * 3], "An opaque pixel that is black is not black.");
	}

	[TestMethod]
	public void ALogoThatIsNotTheRightSizeCannotBeRenderedAsRaw()
	{
		ImageCandidate candidate = Candidate(Slot(EngineIds.Trle, "title-logo"), "logo.png", TestImages.Png(TestImages.Solid(100, 100, 1, 2, 3)));

		Assert.ThrowsException<InvalidOperationException>(() => candidate.RenderRaw());
	}

	[TestMethod]
	public void AWebpForATrxPictureIsCopiedAndAChangedOneBecomesAPngBecauseNothingWritesWebp()
	{
		ImageSlot slot = Slot(EngineIds.Tr1x, "legal-screen");
		byte[] webp = TestImages.Webp(TestImages.Gradient(160, 90));

		ImageCandidate candidate = Candidate(slot, "legal.webp", webp);

		Assert.IsTrue(candidate.IsReady);
		Assert.IsTrue(candidate.Render().IsCopy);
		Assert.AreEqual(".webp", candidate.Render().Extension);
		CollectionAssert.AreEqual(webp, candidate.Render().Bytes);

		// The same picture as a version for a shape that it is not near needs the crop, and a WEBP cannot be written again.
		ImageCandidate version = Candidate(slot, "legal.webp", webp, new ImageCheckContext(VersionShape: ScreenShape.FourByThree, MainExtension: ".webp"));
		ImageCandidate cropped = version.ApplyFix(ImageFixKind.CropToShape);

		Assert.AreEqual(ImageProblemKind.VersionShape, version.Problems.Single().Kind);
		Assert.IsTrue(cropped.Problems.Any(static problem => problem.Kind == ImageProblemKind.VersionFileName), "A cropped picture cannot be a WEBP again, so it needs the picture to be a PNG too.");
		Assert.ThrowsException<InvalidOperationException>(() => cropped.Render(".webp"));
	}

	[TestMethod]
	public void AJpegAndAPngAreKeptForTheTombEngineScreensAndABitmapIsConvertedToPng()
	{
		ImageSlot title = Slot(EngineIds.Ten, "title-loading-screen");

		ImageOutput jpeg = Candidate(title, "main.jpeg", TestImages.Jpeg(TestImages.Gradient(64, 36))).Render();
		ImageOutput png = Candidate(title, "main.png", TestImages.Png(TestImages.Gradient(64, 36))).Render();
		ImageOutput bitmap = Candidate(title, "main.bmp", TestImages.Bitmap24(TestImages.Gradient(64, 36))).Render();
		ImageOutput webp = Candidate(title, "main.webp", TestImages.Webp(TestImages.Gradient(64, 36))).Render();

		Assert.AreEqual(".jpeg", jpeg.Extension, "The JPEG keeps the spelling that the user gave its name.");
		Assert.IsTrue(jpeg.IsCopy);
		Assert.AreEqual(".png", png.Extension);
		Assert.IsTrue(png.IsCopy);
		Assert.AreEqual(".png", bitmap.Extension);
		Assert.IsFalse(bitmap.IsCopy);
		Assert.AreEqual(".png", webp.Extension);
		Assert.IsFalse(webp.IsCopy);
		Assert.AreEqual(ImageFileFormat.Png, ImageDecoder.Sniff(bitmap.Bytes));
	}

	[TestMethod]
	public void TheTombEngineLogoIsAlwaysAPng()
	{
		ImageSlot logo = Slot(EngineIds.Ten, "title-logo");

		ImageOutput fromJpeg = Candidate(logo, "logo.jpg", TestImages.Jpeg(TestImages.Gradient(200, 50))).Render(".png");
		ImageOutput fromPng = Candidate(logo, "logo.png", TestImages.Png(TestImages.Gradient(200, 50, alpha: 120))).Render(".png");

		Assert.AreEqual(".png", fromJpeg.Extension);
		Assert.AreEqual(ImageFileFormat.Png, ImageDecoder.Sniff(fromJpeg.Bytes));
		Assert.IsTrue(fromPng.IsCopy, "The alpha of the logo is kept: the engine draws it with full alpha.");
	}

	[TestMethod]
	public void ASplashPictureOfTheRightSizeIsReadyAndALargerOneOfTheShapeIsResized()
	{
		ImageSlot slot = SplashLikeSlot();

		Assert.IsTrue(Candidate(slot, "splash.bmp", TestImages.Bitmap24(TestImages.Gradient(768, 384))).IsReady);

		ImageCandidate large = Candidate(slot, "splash.png", TestImages.Png(TestImages.Gradient(1536, 768)));
		ImageProblem problem = large.Problems.Single();

		Assert.AreEqual(ImageProblemKind.Size, problem.Kind);
		Assert.AreEqual(new ImageSize(1024, 512), problem.Target, "The largest of the sizes that is not bigger than the picture.");
		CollectionAssert.AreEqual(new[] { ImageFixKind.Resize }, problem.Fixes.ToArray());

		ImageCandidate resized = large.ApplyDefaultFixes();

		Assert.IsTrue(resized.IsReady);
		Assert.AreEqual(1024, resized.Pixels?.Width);
		Assert.AreEqual(".bmp", resized.Render(".bmp").Extension);
	}

	[TestMethod]
	public void ASplashPictureThatIsNotTwoToOneHasBothTheBarsAndTheCropForTheUserToChooseFrom()
	{
		ImageSlot slot = SplashLikeSlot();

		ImageCandidate candidate = Candidate(slot, "splash.png", TestImages.Png(TestImages.Gradient(1200, 900)));
		ImageProblem problem = candidate.Problems.Single();

		Assert.AreEqual(new ImageSize(1024, 512), problem.Target);
		CollectionAssert.AreEqual(new[] { ImageFixKind.Fit, ImageFixKind.Fill }, problem.Fixes.ToArray());

		ImageCandidate bars = candidate.ApplyFix(ImageFixKind.Fit);
		ImageCandidate crop = candidate.ApplyFix(ImageFixKind.Fill);

		Assert.IsTrue(bars.IsReady);
		Assert.IsTrue(crop.IsReady);
		Assert.AreEqual((byte)255, TestImages.Pixel(bars.Pixels!, 0, 0).A, "The bars of a splash picture are black and opaque.");
		Assert.AreEqual((byte)0, TestImages.Pixel(bars.Pixels!, 0, 0).R);
		Assert.AreEqual(1024, crop.Pixels?.Width);
	}

	[TestMethod]
	public void ASplashPictureThatIsSmallerThanEverySizeIsFittedAndNeverEnlarged()
	{
		ImageCandidate candidate = Candidate(SplashLikeSlot(), "splash.png", TestImages.Png(TestImages.Gradient(400, 200)));
		ImageProblem problem = candidate.Problems.Single();

		Assert.AreEqual(new ImageSize(512, 256), problem.Target);
		CollectionAssert.AreEqual(new[] { ImageFixKind.Fit }, problem.Fixes.ToArray(), "A crop would have to be enlarged.");

		ImageCandidate fitted = candidate.ApplyFix(ImageFixKind.Fit);

		Assert.IsTrue(fitted.IsReady);
		Assert.AreEqual((byte)0, TestImages.Pixel(fitted.Pixels!, 10, 128).R, "The picture is 400 pixels wide in the middle of 512: 56 black pixels on each side, and it is not enlarged.");
	}

	[TestMethod]
	public void AFixThatTheProblemsDoNotOfferIsRefused()
	{
		ImageCandidate candidate = Candidate(Slot(EngineIds.Trng, "title-logo"), "logo.png", TestImages.Png(TestImages.Solid(800, 400, 1, 2, 3)));

		Assert.ThrowsException<InvalidOperationException>(() => candidate.ApplyFix(ImageFixKind.CropToShape));
		Assert.ThrowsException<InvalidOperationException>(() => candidate.ApplyFix(ImageFixKind.SaveBothAsPng));
	}

	[TestMethod]
	public void AVersionHasToBeNearItsShapeAndHaveTheTypeOfThePicture()
	{
		ImageSlot slot = Slot(EngineIds.Tr2x, "legal-screen");
		RasterImage wide = TestImages.Gradient(160, 90);

		// A PNG for a picture that is a WEBP: it needs the picture to be saved as a PNG too.
		ImageCandidate wrongType = Candidate(slot, "legal.png", TestImages.Png(TestImages.Gradient(120, 90)), new ImageCheckContext(VersionShape: ScreenShape.FourByThree, MainExtension: ".webp"));

		Assert.AreEqual(ImageProblemKind.VersionFileName, wrongType.Problems.Single().Kind);
		CollectionAssert.AreEqual(new[] { ImageFixKind.SaveBothAsPng }, wrongType.Problems.Single().Fixes.ToArray());
		Assert.AreEqual(".webp", wrongType.Problems.Single().FileName);
		Assert.IsTrue(wrongType.ApplyFix(ImageFixKind.SaveBothAsPng).IsReady);
		Assert.AreEqual(".png", wrongType.ApplyFix(ImageFixKind.SaveBothAsPng).Render(".webp").Extension, "Saved as PNG, whatever the picture was.");

		// A version of the right type that is not near its shape: the crop to the shape, centred.
		ImageCandidate wrongShape = Candidate(slot, "legal.png", TestImages.Png(wide), new ImageCheckContext(VersionShape: ScreenShape.FourByThree, MainExtension: ".png"));
		ImageProblem shape = wrongShape.Problems.Single();

		Assert.AreEqual(ImageProblemKind.VersionShape, shape.Kind);
		Assert.AreEqual(ScreenShape.FourByThree, shape.Shape);

		ImageCandidate cropped = wrongShape.ApplyFix(ImageFixKind.CropToShape);

		Assert.IsTrue(cropped.IsReady);
		Assert.AreEqual(120, cropped.Pixels?.Width);
		Assert.AreEqual(90, cropped.Pixels?.Height);

		// Near the shape is enough: 1.3 against 1.333 is within the tolerance.
		Assert.IsTrue(Candidate(slot, "legal.png", TestImages.Png(TestImages.Gradient(130, 100)), new ImageCheckContext(VersionShape: ScreenShape.FourByThree, MainExtension: ".png")).IsReady);
	}

	[TestMethod]
	public void AVersionOfAnotherTypeIsConvertedWhenThePictureIsAPngOrABitmap()
	{
		ImageSlot slot = Slot(EngineIds.Tr1x, "legal-screen");
		RasterImage picture = TestImages.Gradient(120, 90);

		ImageCandidate forPng = Candidate(slot, "v.webp", TestImages.Webp(picture), new ImageCheckContext(VersionShape: ScreenShape.FourByThree, MainExtension: ".png"));
		ImageCandidate forBitmap = Candidate(slot, "v.png", TestImages.Png(picture), new ImageCheckContext(VersionShape: ScreenShape.FourByThree, MainExtension: ".bmp"));

		Assert.IsTrue(forPng.IsReady);
		Assert.AreEqual(ImageFileFormat.Png, ImageDecoder.Sniff(forPng.Render(".png").Bytes));
		Assert.IsTrue(forBitmap.IsReady);
		Assert.AreEqual(ImageFileFormat.Bitmap, ImageDecoder.Sniff(forBitmap.Render(".bmp").Bytes));
	}

	[TestMethod]
	public void APictureThatHasVersionsOfAnotherTypeAsksForPngWhenItWouldBeAWebpOrAJpeg()
	{
		ImageSlot slot = Slot(EngineIds.Tr1x, "legal-screen");
		ImageCheckContext withPngVersion = new(VersionExtensions: [".png"]);

		// A WEBP is copied as it is, so its PNG version would not have its name any more.
		ImageCandidate webp = Candidate(slot, "legal.webp", TestImages.Webp(TestImages.Gradient(160, 90)), withPngVersion);

		Assert.AreEqual(ImageProblemKind.VersionFileName, webp.Problems.Single().Kind);
		Assert.IsTrue(webp.ApplyFix(ImageFixKind.SaveBothAsPng).IsReady);

		// A PNG picture takes the versions along: they are made again as PNG files.
		Assert.IsTrue(Candidate(slot, "legal.png", TestImages.Png(TestImages.Gradient(160, 90)), new ImageCheckContext(VersionExtensions: [".webp", ".jpg"])).IsReady);
	}
}
