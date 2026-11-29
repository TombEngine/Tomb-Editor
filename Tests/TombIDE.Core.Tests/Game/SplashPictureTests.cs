using TombIDE.Core.Engines;
using TombIDE.Core.Game;
using TombIDE.Core.Launching;
using TombIDE.Core.Projects;
using TombIDE.Core.Tests.Shell;
using TombIDE.Core.Tests.Support;
using TombIDE.Fixtures;
using EngineIds = TombIDE.Fixtures.EngineIds;

namespace TombIDE.Core.Tests.Game;

/// <summary>
/// The picture of the splash screen (plan step 8.2c, rules U04, U05 and U12): a bitmap of one of three sizes, PNG and JPG converted, a picture of another shape fitted or cropped, Remove
/// Picture with Undo, and the preview that runs the launcher of TombIDE with <c>-p</c>.
/// </summary>
[TestClass]
public class SplashPictureTests : ImageSlotStoreTestBase
{
	private static ImageSlot Splash => SplashPicture.Slot;

	private Project CreateProject(string engine = EngineIds.Trng)
		=> Game.CreateProject(engine);

	private static string FileOf(Project project)
		=> GameWorkspace.Engine(project, "splash.bmp");

	[TestMethod]
	public void TheSlotHasTheThreeSizesAndTheBitmapThatTheOldPageHad()
	{
		CollectionAssert.AreEqual(new[] { new ImageSize(512, 256), new ImageSize(768, 384), new ImageSize(1024, 512) }, SplashPicture.Sizes.ToArray());
		Assert.AreEqual("splash.bmp", ((FixedFileLocator)Splash.Locator).Path);
		Assert.IsTrue(Splash.MayBeNotSet, "Without a picture the launcher shows no splash.");
		Assert.IsTrue(Splash.Rules.OffersFill);
		Assert.AreEqual(ScreenFit.None, Splash.Fit);
		Assert.AreEqual(BlankKind.None, Splash.Blank);
		Assert.IsNull(Splash.Default);
	}

	[TestMethod]
	public async Task AProjectWithoutAPictureHasNoSplashAndItIsNoProblem()
	{
		Project project = CreateProject();

		ImageSlotState state = await Store.ReadAsync(() => project, Splash);

		Assert.AreEqual(ImageSlotStatus.NotSet, state.Status);
		Assert.AreEqual(0, state.Problems.Count);
		Assert.IsTrue(state.CanChoose);
		Assert.IsFalse(state.CanReset);
		Assert.IsFalse(state.CanUseBlank);
		Assert.IsTrue(SplashPicture.IsSupported(project));
	}

	[TestMethod]
	public async Task ABitmapOfOneOfTheSizesIsCopiedAsItIs()
	{
		Project project = CreateProject();
		byte[] bitmap = TestImages.Bitmap24(TestImages.Gradient(768, 384, blue: 12));

		ImageCandidate candidate = await Store.CheckAsync(() => project, Splash, UserFile("splash.bmp", bitmap));
		ImageChange change = await Store.UseAsync(() => project, Splash, candidate, Scripts);

		Assert.IsTrue(candidate.IsReady);
		Assert.AreEqual("splash.bmp", change.File);
		CollectionAssert.AreEqual(bitmap, Bytes(FileOf(project)));

		ImageSlotState state = await Store.ReadAsync(() => project, Splash);

		Assert.AreEqual(ImageSlotStatus.Custom, state.Status);
		Assert.AreEqual(new ImageSize(768, 384), state.Info?.Size);
	}

	[TestMethod]
	public async Task APngBecomesABitmapWithoutAsking()
	{
		Project project = CreateProject();

		ImageCandidate candidate = await Store.CheckAsync(() => project, Splash, UserFile("splash.png", TestImages.Png(TestImages.Gradient(512, 256))));

		_ = await Store.UseAsync(() => project, Splash, candidate, Scripts);

		Assert.AreEqual(ImageFileFormat.Bitmap, ImageDecoder.Sniff(Bytes(FileOf(project))));
	}

	[TestMethod]
	public async Task ABitmapOfTheOldPageSizeThatIsNotOneOfTheThreeNeedsAFix()
	{
		Project project = CreateProject();
		ImageCandidate candidate = await Store.CheckAsync(() => project, Splash, UserFile("old.bmp", TestImages.Bitmap24(TestImages.Gradient(460, 230))));

		Assert.IsFalse(candidate.IsReady);

		ImageProblem problem = candidate.Problems.Single();

		Assert.AreEqual(ImageProblemKind.Size, problem.Kind);
		Assert.AreEqual(new ImageSize(512, 256), problem.Target, "The picture is smaller than every size: it is fitted, never enlarged.");
		CollectionAssert.AreEqual(new[] { ImageFixKind.Fit }, problem.Fixes.ToArray());

		ImageCandidate fitted = candidate.ApplyDefaultFixes();

		Assert.IsTrue(fitted.IsReady);

		_ = await Store.UseAsync(() => project, Splash, fitted, Scripts);

		Assert.AreEqual(new ImageSize(512, 256), (await Store.ReadAsync(() => project, Splash)).Info?.Size);
	}

	[TestMethod]
	public async Task APictureOfAnotherShapeIsFittedWithBlackBarsOrCroppedAtTheUsersChoice()
	{
		Project project = CreateProject();
		ImageCandidate candidate = await Store.CheckAsync(() => project, Splash, UserFile("square.png", TestImages.Png(TestImages.Gradient(1100, 1100))));

		CollectionAssert.AreEqual(new[] { ImageFixKind.Fit, ImageFixKind.Fill }, candidate.Problems.Single().Fixes.ToArray());

		ImageCandidate bars = candidate.ApplyFix(ImageFixKind.Fit);
		ImageCandidate crop = candidate.ApplyFix(ImageFixKind.Fill);

		Assert.IsTrue(bars.IsReady);
		Assert.IsTrue(crop.IsReady);
		Assert.AreEqual((byte)0, TestImages.Pixel(bars.Pixels!, 0, 0).R, "A bar is black.");
		Assert.AreEqual(1024, crop.Pixels?.Width);
	}

	[TestMethod]
	public async Task RemovePictureGoesToTheRecycleBinAndUndoBringsItBack()
	{
		Project project = CreateProject();
		byte[] bitmap = TestImages.Bitmap24(TestImages.Gradient(512, 256));

		File.WriteAllBytes(FileOf(project), bitmap);

		ImageChange? removed = await Store.RemoveAsync(() => project, Splash);

		Assert.IsNotNull(removed);
		Assert.AreEqual(FileOf(project), Recycler.Recycled.Single());
		Assert.AreEqual(ImageSlotStatus.NotSet, (await Store.ReadAsync(() => project, Splash)).Status);

		await removed.Undo.UndoAsync(() => project, Scripts);

		CollectionAssert.AreEqual(bitmap, Bytes(FileOf(project)));
		Assert.AreEqual(ImageSlotStatus.Custom, (await Store.ReadAsync(() => project, Splash)).Status);
	}

	[TestMethod]
	public async Task ABitmapThatCannotBeReadIsReportedAsUnreadable()
	{
		Project project = CreateProject();

		File.WriteAllBytes(FileOf(project), [(byte)'B', (byte)'M', 1, 2, 3]);

		Assert.AreEqual(ImageSlotStatus.Unreadable, (await Store.ReadAsync(() => project, Splash)).Status);
	}

	[TestMethod]
	public async Task APictureThatTheLauncherCannotUseHasASizeProblemWithNoFixWhenItIsAlreadyInTheProject()
	{
		Project project = CreateProject();

		File.WriteAllBytes(FileOf(project), TestImages.Bitmap24(TestImages.Gradient(500, 250)));

		ImageSlotState state = await Store.ReadAsync(() => project, Splash);

		Assert.AreEqual(ImageProblemKind.Size, state.Problems.Single().Kind);
		Assert.IsFalse(state.Problems.Single().HasFix, "The page does not change a file that is in the project already.");
	}

	[TestMethod]
	public void TheLiveGameLauncherPreviewRunsTheLauncherOfTombIdeWithTheArgumentThatShowsTheSplash()
	{
		Project project = CreateProject();
		var starter = new FakeProgramStarter();
		var launcher = new GameLauncher(new FakeGameProbe(), starter);

		SplashPreviewDecision evaluated = launcher.EvaluateSplashPreview(project);
		SplashPreviewDecision started = launcher.StartSplashPreview(project);

		Assert.AreEqual(SplashPreviewStatus.Ready, evaluated.Status);
		Assert.AreEqual(SplashPreviewStatus.Ready, started.Status);
		Assert.AreEqual(project.FindProjectLauncher(), started.LauncherPath);
		Assert.AreEqual(1, starter.Programs.Count, "Evaluating starts nothing.");
		Assert.AreEqual(project.FindProjectLauncher(), starter.Programs[0].FileName);
		CollectionAssert.AreEqual(new[] { "-p" }, starter.Programs[0].Arguments);
		Assert.AreEqual(project.Root, starter.Programs[0].WorkingDirectory, ignoreCase: true);
	}

	[TestMethod]
	public void AProgramOfTheUserInPlaceOfTheLauncherCannotShowTheSplash()
	{
		FixtureProject fixture = Game.Workspace.CreateProject(EngineIds.Trng, new FixtureOptions { WithExternalLevel = false }, "Own Launcher");

		VersionResource.WriteStampedFile(fixture.Absolute("PLAY.exe"), originalFilename: "myplayer.exe");

		Project project = Documents.ProjectOf(fixture);
		var starter = new FakeProgramStarter();

		SplashPreviewDecision decision = new GameLauncher(new FakeGameProbe(), starter).StartSplashPreview(project);

		Assert.AreEqual(SplashPreviewStatus.NotTombIdeLauncher, decision.Status);
		Assert.AreEqual(0, starter.Programs.Count);
	}

	[TestMethod]
	public void AProjectWithoutALauncherHasNoPreview()
	{
		FixtureProject fixture = Game.Workspace.CreateProject(EngineIds.Trng, new FixtureOptions { LegacyStructure = true, WithExternalLevel = false }, "Old Project");
		var starter = new FakeProgramStarter();

		SplashPreviewDecision decision = new GameLauncher(new FakeGameProbe(), starter).StartSplashPreview(Documents.ProjectOf(fixture));

		Assert.AreEqual(SplashPreviewStatus.NoLauncher, decision.Status);
		Assert.IsNull(decision.LauncherPath);
		Assert.AreEqual(0, starter.Programs.Count, "The engine executable is not run with -p.");
	}

	[TestMethod]
	public void AFailureToStartTheLauncherIsReported()
	{
		Project project = CreateProject();
		var starter = new FakeProgramStarter { Failure = new IOException("denied") };

		Assert.ThrowsException<TombIDE.Core.Processes.ProcessStartException>(() => new GameLauncher(new FakeGameProbe(), starter).StartSplashPreview(project));
	}

	[TestMethod]
	public void TheLaunchGateStillStartsTheEngineExecutableOfAProjectWithoutALauncher()
	{
		FixtureProject fixture = Game.Workspace.CreateProject(EngineIds.Trng, new FixtureOptions { LegacyStructure = true, WithExternalLevel = false }, "Old Project");
		Project project = Documents.ProjectOf(fixture);

		Assert.IsNull(project.FindProjectLauncher());
		Assert.AreEqual(fixture.Absolute("tomb4.exe"), project.FindLauncher(), ignoreCase: true);
	}

	[TestMethod]
	public void AProjectThatHadALauncherFindsItAgainWhenItWasMovedAndNoneWhenItIsGone()
	{
		FixtureProject fixture = Game.Workspace.CreateProject(EngineIds.Trng, new FixtureOptions { WithExternalLevel = false }, "Moving Launcher");
		Project project = Documents.ProjectOf(fixture);

		File.Move(fixture.Absolute("PLAY.exe"), fixture.Absolute("Other Name.exe"));

		Assert.AreEqual(fixture.Absolute("Other Name.exe"), project.FindProjectLauncher(), ignoreCase: true);

		File.Delete(fixture.Absolute("Other Name.exe"));

		Assert.IsNull(project.FindProjectLauncher());
		Assert.AreEqual(fixture.Absolute("Engine/tomb4.exe"), project.FindLauncher(), ignoreCase: true, "The engine executable launches the game when the launcher is gone.");
	}
}
