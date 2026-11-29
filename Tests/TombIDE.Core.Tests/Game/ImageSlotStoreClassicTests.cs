using Nickelony.Toolkit.NativeIcons;
using TombIDE.Core.Engines;
using TombIDE.Core.Game;
using TombIDE.Core.Projects;
using TombIDE.Core.Tests.Support;
using EngineIds = TombIDE.Fixtures.EngineIds;

namespace TombIDE.Core.Tests.Game;

/// <summary>
/// The pictures of the classic engines (plan step 8.2b): the loading screen <c>load.bmp</c> and the logo <c>data/uklogo.pak</c>, as the old Utilities page handled them, with Undo in place of
/// the questions.
/// </summary>
[TestClass]
public class ImageSlotStoreClassicTests : ImageSlotStoreTestBase
{
	[TestMethod]
	[DataRow(EngineIds.Trle)]
	[DataRow(EngineIds.Trng)]
	public async Task ANewProjectHoldsThePicturesOfThePackage(string engine)
	{
		Project project = Game.CreateProject(engine);

		ImageSlotState loading = await ReadAsync(project, "loading-screen");
		ImageSlotState logo = await ReadAsync(project, "title-logo");

		Assert.AreEqual(ImageSlotStatus.Default, loading.Status);
		Assert.AreEqual(GameWorkspace.Engine(project, "load.bmp"), loading.PicturePath);
		Assert.AreEqual(new ImageSize(64, 48), loading.Info?.Size);
		Assert.IsFalse(loading.CanReset, "It is the picture of the package already.");
		Assert.IsTrue(loading.CanUseBlank);
		Assert.AreEqual(0, loading.Problems.Count);

		Assert.AreEqual(ImageSlotStatus.Default, logo.Status);
		Assert.AreEqual(new ImageSize(512, 256), logo.Info?.Size);
		Assert.IsTrue(logo.Info?.Alpha.Transparent > 0);
	}

	[TestMethod]
	public async Task APictureOfTheUserBecomesThe24BitLoadingScreenAndUndoBringsTheOldOneBack()
	{
		Project project = Game.CreateProject(EngineIds.Trng);
		byte[] original = Bytes(GameWorkspace.Engine(project, "load.bmp"));
		string user = UserFile("mine.png", TestImages.Png(TestImages.Gradient(800, 600, blue: 120)));
		byte[] userBytes = Bytes(user);

		ImageSlot slot = Slot(project, "loading-screen");
		ImageCandidate candidate = await Store.CheckAsync(() => project, slot, user);

		Assert.IsTrue(candidate.IsReady);

		ImageChange change = await Store.UseAsync(() => project, slot, candidate, Scripts);

		Assert.AreEqual(ImageChangeKind.PictureUsed, change.Kind);
		Assert.AreEqual("load.bmp", change.File);
		Assert.AreEqual(ImageFileFormat.Bitmap, ImageDecoder.Sniff(Bytes(GameWorkspace.Engine(project, "load.bmp"))));
		Assert.AreEqual(new ImageSize(800, 600), Info(Bytes(GameWorkspace.Engine(project, "load.bmp"))).Size);
		CollectionAssert.AreEqual(userBytes, Bytes(user), "The file of the user is never changed.");

		ImageSlotState custom = await ReadAsync(project, "loading-screen");

		Assert.AreEqual(ImageSlotStatus.Custom, custom.Status);
		Assert.IsTrue(custom.CanReset);

		await change.Undo.UndoAsync(() => project, Scripts);

		CollectionAssert.AreEqual(original, Bytes(GameWorkspace.Engine(project, "load.bmp")));
		Assert.AreEqual(ImageSlotStatus.Default, (await ReadAsync(project, "loading-screen")).Status);
		Assert.IsTrue(change.Undo.IsDone);
	}

	[TestMethod]
	public async Task ABitmapOfTheRightDepthIsWrittenAsItIs()
	{
		Project project = Game.CreateProject(EngineIds.Trle);
		byte[] bitmap = TestImages.Bitmap24(TestImages.Gradient(320, 200, blue: 77));

		_ = await UseAsync(project, "loading-screen", "mine.bmp", bitmap);

		CollectionAssert.AreEqual(bitmap, Bytes(GameWorkspace.Engine(project, "load.bmp")));
	}

	[TestMethod]
	public async Task UseBlankWritesOneBlackPixelAndResetBringsThePackagePictureBackWithoutAQuestion()
	{
		Project project = Game.CreateProject(EngineIds.Trng);
		ImageSlot slot = Slot(project, "loading-screen");

		ImageChange blank = await Store.UseBlankAsync(() => project, slot);
		ImageSlotState blanked = await ReadAsync(project, "loading-screen");

		Assert.AreEqual(ImageChangeKind.BlankUsed, blank.Kind);
		Assert.AreEqual(ImageSlotStatus.Blank, blanked.Status);
		Assert.AreEqual(new ImageSize(1, 1), blanked.Info?.Size);
		Assert.IsFalse(blanked.CanUseBlank, "It is blank already.");
		Assert.IsTrue(blanked.CanReset);

		ImageChange reset = await Store.ResetAsync(() => project, slot, Scripts);

		Assert.AreEqual(ImageChangeKind.DefaultRestored, reset.Kind);
		Assert.AreEqual(ImageSlotStatus.Default, (await ReadAsync(project, "loading-screen")).Status);

		// Undo of the reset is the blank again, and undo of that is the picture it started with.
		await reset.Undo.UndoAsync(() => project, Scripts);

		Assert.AreEqual(ImageSlotStatus.Blank, (await ReadAsync(project, "loading-screen")).Status);

		await blank.Undo.UndoAsync(() => project, Scripts);

		Assert.AreEqual(ImageSlotStatus.Default, (await ReadAsync(project, "loading-screen")).Status);
	}

	[TestMethod]
	public async Task ALogoBecomesAPakFileThatThePackagesToolsReadBack()
	{
		Project project = Game.CreateProject(EngineIds.Trng);
		RasterImage logo = TestImages.With(TestImages.Solid(512, 256, 0, 0, 0, 0), 30, 40, 10, 200, 90, 255);

		ImageChange change = await UseAsync(project, "title-logo", "logo.png", TestImages.Png(logo));

		Assert.AreEqual("data/uklogo.pak", change.File);

		byte[] raw = UkLogoPak.Unpack(Bytes(GameWorkspace.Engine(project, "data/uklogo.pak")));

		int offset = ((40 * 512) + 30) * 3;

		CollectionAssert.AreEqual(new byte[] { 10, 200, 90 }, raw[offset..(offset + 3)]);

		ImageSlotState state = await ReadAsync(project, "title-logo");

		Assert.AreEqual(ImageSlotStatus.Custom, state.Status);
		Assert.AreEqual(1L, state.Info?.Alpha.Opaque);
	}

	[TestMethod]
	public async Task ALogoOfAnotherSizeIsFittedWhenTheFixIsApplied()
	{
		Project project = Game.CreateProject(EngineIds.Trng);
		ImageSlot slot = Slot(project, "title-logo");
		string user = UserFile("big.png", TestImages.Png(TestImages.Gradient(1024, 300)));

		ImageCandidate candidate = await Store.CheckAsync(() => project, slot, user);

		Assert.IsFalse(candidate.IsReady);
		ImageSlotException refused = await Assert.ThrowsExceptionAsync<ImageSlotException>(() => Store.UseAsync(() => project, slot, candidate, Scripts));

		Assert.AreEqual(ImageSlotProblem.PictureHasProblems, refused.Problem);
		Assert.AreEqual(ImageSlotStatus.Default, (await ReadAsync(project, "title-logo")).Status, "Nothing was written.");

		_ = await Store.UseAsync(() => project, slot, candidate.ApplyDefaultFixes(), Scripts);

		Assert.AreEqual(ImageSlotStatus.Custom, (await ReadAsync(project, "title-logo")).Status);
	}

	[TestMethod]
	public async Task TheBlankLogoDrawsNothingAndResetBringsTheLogoOfThePackageBack()
	{
		Project project = Game.CreateProject(EngineIds.Trle);
		ImageSlot slot = Slot(project, "title-logo");

		_ = await Store.UseBlankAsync(() => project, slot);

		ImageSlotState blank = await ReadAsync(project, "title-logo");

		Assert.AreEqual(ImageSlotStatus.Blank, blank.Status);
		Assert.AreEqual(0, blank.Info?.Alpha.Opaque);
		CollectionAssert.AreEqual(new byte[] { 0, 0, 6, 0 }, Bytes(GameWorkspace.Engine(project, "data/uklogo.pak"))[..4]);

		_ = await Store.ResetAsync(() => project, slot, Scripts);

		CollectionAssert.AreEqual(GameWorkspace.DefaultLogoPak, Bytes(GameWorkspace.Engine(project, "data/uklogo.pak")));
	}

	[TestMethod]
	public async Task AMissingFileIsAProblemThatResetFixesAndAFileThatIsNoPictureIsUnreadable()
	{
		Project project = Game.CreateProject(EngineIds.Trng);

		File.Delete(GameWorkspace.Engine(project, "load.bmp"));
		File.WriteAllBytes(GameWorkspace.Engine(project, "data/uklogo.pak"), [1, 2, 3, 4, 5, 6]);

		ImageSlotState missing = await ReadAsync(project, "loading-screen");
		ImageSlotState broken = await ReadAsync(project, "title-logo");

		Assert.AreEqual(ImageSlotStatus.Missing, missing.Status);
		Assert.AreEqual(ImageProblemKind.Missing, missing.Problems.Single().Kind);
		CollectionAssert.AreEqual(new[] { ImageFixKind.ResetToDefault }, missing.Problems.Single().Fixes.ToArray());
		Assert.IsFalse(missing.IsInformation);

		Assert.AreEqual(ImageSlotStatus.Unreadable, broken.Status);
		Assert.AreEqual(ImageProblemKind.Unreadable, broken.Problems.Single().Kind);

		_ = await Store.ResetAsync(() => project, Slot(project, "loading-screen"), Scripts);
		_ = await Store.ResetAsync(() => project, Slot(project, "title-logo"), Scripts);

		Assert.AreEqual(ImageSlotStatus.Default, (await ReadAsync(project, "loading-screen")).Status);
		Assert.AreEqual(ImageSlotStatus.Default, (await ReadAsync(project, "title-logo")).Status);
	}

	[TestMethod]
	public async Task TheLoadedPictureOfALogoIsItsPixelsWithBlackAsTransparent()
	{
		Project project = Game.CreateProject(EngineIds.Trng);

		DecodedImage? logo = await Store.LoadPictureAsync(() => project, Slot(project, "title-logo"));
		DecodedImage? loading = await Store.LoadPictureAsync(() => project, Slot(project, "loading-screen"));

		Assert.AreEqual(512, logo?.Width);
		Assert.AreEqual(0, TestImages.Pixel(logo!.Pixels, 0, 0).A);
		Assert.AreEqual((byte)220, TestImages.Pixel(logo.Pixels, 100, 100).R);
		Assert.AreEqual(64, loading?.Width);
	}

	[TestMethod]
	public async Task TheSlotsOfAnEngineWithoutOnesHaveNothingToWrite()
	{
		Project project = Game.CreateProject(EngineIds.Trng);
		ImageSlot tenOnly = EngineCatalog.BuiltIn.Get(EngineIds.Tr1x).Images.Find("legal-screen")!;

		ImageSlotState state = await Store.ReadAsync(() => project, tenOnly);

		Assert.AreEqual(ImageSlotStatus.ScriptMissing, state.Status, "The game flow of another engine is not in this project.");
		Assert.IsFalse(state.CanChoose);
		await Assert.ThrowsExceptionAsync<ImageSlotException>(() => Store.UseBlankAsync(() => project, tenOnly));
	}

	[TestMethod]
	public async Task AWriteThatFailsLeavesTheFileAsItWas()
	{
		Project project = Game.CreateProject(EngineIds.Trng);
		byte[] before = Bytes(GameWorkspace.Engine(project, "load.bmp"));
		string[] files = Directory.GetFiles(project.EngineRoot, "*", SearchOption.AllDirectories).Order().ToArray();

		// A file that is open without sharing cannot be replaced.
		using (var held = new FileStream(GameWorkspace.Engine(project, "load.bmp"), FileMode.Open, FileAccess.Read, FileShare.None))
		{
			ImageSlotException error = await Assert.ThrowsExceptionAsync<ImageSlotException>(() => Store.UseBlankAsync(() => project, Slot(project, "loading-screen")));

			Assert.AreEqual(ImageSlotProblem.WriteFailed, error.Problem);
		}

		CollectionAssert.AreEqual(before, Bytes(GameWorkspace.Engine(project, "load.bmp")));
		CollectionAssert.AreEqual(files, Directory.GetFiles(project.EngineRoot, "*", SearchOption.AllDirectories).Order().ToArray(), "No staged file stays behind.");
	}
}
