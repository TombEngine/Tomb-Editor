using Nickelony.Toolkit.Imaging;
using Nickelony.Toolkit.NativeIcons;
using TombIDE.Core.Engines;
using TombIDE.Core.Game;
using TombIDE.Core.Projects;
using TombIDE.Core.Sessions;
using TombIDE.Core.Tests.Support;
using TombIDE.Fixtures;
using EngineIds = TombIDE.Fixtures.EngineIds;

namespace TombIDE.Core.Tests.Game;

/// <summary>
/// The icon of the launcher (plan step 8.2c, decision Q2): the images are read from the resource of the program, the check wants 256, 48, 32 and 16 pixels (24 is allowed), the missing
/// small sizes are made from the 256 pixel image, and the icon is written through the icon writer of the Toolkit. The tests use the launcher that TombIDE ships.
/// </summary>
[TestClass]
public class LauncherIconServiceTests : ImageSlotStoreTestBase
{
	private LauncherIconService _icons = null!;
	private ProjectSessionManager _manager = null!;

	[TestInitialize]
	public void CreateService()
	{
		_icons = new LauncherIconService(Game.Resources);
		_manager = new ProjectSessionManager(new ProjectOpener(EngineCatalog.BuiltIn), new ProjectLockService(), new ProjectDocumentWriter(EngineCatalog.BuiltIn));

		// The default icons are the ones of the repository, since the generated templates have none.
		foreach (string icon in Directory.GetFiles(Path.Combine(RepositoryResources.TemplatesDirectory, "Defaults", "Game Icons")))
		{
			string target = Path.Combine(Game.TemplatesDirectory, "Defaults", "Game Icons", Path.GetFileName(icon));

			_ = Directory.CreateDirectory(Path.GetDirectoryName(target)!);
			File.Copy(icon, target, overwrite: true);
		}
	}

	[TestCleanup]
	public void DisposeManager()
		=> _manager.DisposeAsync().AsTask().GetAwaiter().GetResult();

	// A fixture project whose launcher is the launcher that TombIDE ships (the fixture writes a stand-in that has no icon resource to write into).
	private FixtureProject CreateFixtureWithLauncher(string engine = EngineIds.Trng, string name = "Icon Project")
	{
		FixtureProject fixture = Game.CreateFixture(engine, name);

		File.Copy(Path.Combine(RepositoryResources.TemplatesDirectory, "Shared", "PLAY.exe"), fixture.Absolute("PLAY.exe"), overwrite: true);

		return fixture;
	}

	private Project CreateProjectWithLauncher(string engine = EngineIds.Trng)
		=> Documents.ProjectOf(CreateFixtureWithLauncher(engine));

	private static RasterImage Picture(int size, byte red)
		=> TestImages.Gradient(size, size, blue: red);

	private static byte[] IcoBytes(params (int Size, byte Red)[] images)
		=> IcoCodec.Encode(new IconImageSet(images.Select(image => image.Size >= 256 ? IconImage.FromPng(Picture(image.Size, image.Red)) : IconImage.FromBitmap(Picture(image.Size, image.Red)))));

	private static int[] SizesOf(LauncherIconState state)
		=> [.. state.Images.Select(static image => image.Width)];

	[TestMethod]
	public async Task AProjectWithoutALauncherHasNoIconToShow()
	{
		FixtureProject fixture = Game.Workspace.CreateProject(EngineIds.Trng, new FixtureOptions { LegacyStructure = true, WithExternalLevel = false }, "Old Project");
		Project project = Documents.ProjectOf(fixture);

		LauncherIconState state = await _icons.ReadAsync(() => project);

		Assert.AreEqual(LauncherIconStatus.NoLauncher, state.Status);
		Assert.IsFalse(state.CanChange);
		await Assert.ThrowsExceptionAsync<LauncherIconException>(() => _icons.ResetAsync(() => project));
	}

	[TestMethod]
	public async Task ALauncherWithoutAnIconListsEverySizeAsMissingWithNoFix()
	{
		Project project = CreateProjectWithLauncher();

		LauncherIconState state = await _icons.ReadAsync(() => project);

		Assert.AreEqual(LauncherIconStatus.NoIcon, state.Status);
		Assert.IsTrue(state.CanChange);
		CollectionAssert.AreEqual(new[] { 256, 48, 32, 16 }, state.Problems.Select(static problem => problem.Size).ToArray());
		Assert.IsFalse(state.Problems.Any(static problem => problem.CanFix));
		Assert.IsFalse(state.IsDefault);
	}

	[TestMethod]
	[DataRow(EngineIds.Ten, "TombEngine.ico")]
	[DataRow(EngineIds.Trng, "TRNG.ico")]
	[DataRow(EngineIds.Tr2x, "TR2X.ico")]
	[DataRow(EngineIds.Tr3x, "TR3X.ico")]
	public async Task TheDefaultIconIsWrittenWithEverySizeAndIsRecognizedAsTheDefault(string engine, string iconFile)
	{
		Project project = CreateProjectWithLauncher(engine);

		LauncherIconChange change = await _icons.ResetAsync(() => project);
		LauncherIconState state = await _icons.ReadAsync(() => project);

		Assert.AreEqual(project.FindProjectLauncher(), change.LauncherFile);
		Assert.AreEqual(LauncherIconStatus.Ready, state.Status);
		Assert.IsTrue(state.IsDefault, iconFile);
		Assert.AreEqual(0, state.Problems.Count);
		CollectionAssert.IsSubsetOf(new[] { 256, 48, 32, 16 }, SizesOf(state));
		Assert.IsTrue(state.Images.All(static image => image.Pixels is not null), "Every image can be shown.");
		Assert.AreEqual(256, state.Images[0].Width, "The largest first.");
	}

	[TestMethod]
	public async Task AnIconWithoutTheSmallSizesNeedsThemAndTheFixMakesThemFromTheLargeImage()
	{
		Project project = CreateProjectWithLauncher();
		byte[] ico = IcoBytes((256, 40), (48, 41));
		string file = UserFile("mine.ico", ico);

		LauncherIconCandidate candidate = await _icons.CheckAsync(file);

		Assert.IsFalse(candidate.IsReady);
		CollectionAssert.AreEqual(new[] { 32, 16 }, candidate.Problems.Select(static problem => problem.Size).ToArray());
		Assert.IsTrue(candidate.CanAddMissingSizes);
		await Assert.ThrowsExceptionAsync<LauncherIconException>(() => _icons.UseAsync(() => project, candidate));

		LauncherIconCandidate fixedIcon = candidate.AddMissingSizes();

		Assert.IsTrue(fixedIcon.IsReady);
		Assert.AreEqual(2, candidate.Problems.Count, "The candidate that was checked is as it was.");

		_ = await _icons.UseAsync(() => project, fixedIcon);

		LauncherIconState state = await _icons.ReadAsync(() => project);

		CollectionAssert.AreEqual(new[] { 256, 48, 32, 16 }, SizesOf(state));
		Assert.AreEqual(0, state.Problems.Count);
		Assert.IsFalse(state.IsDefault);
		CollectionAssert.AreEqual(ico, Bytes(file), "The file of the user is never changed.");
		Assert.AreEqual(32, state.Images[2].Pixels?.Width);
		Assert.AreEqual((byte)255, TestImages.Pixel(state.Images[2].Pixels!, 5, 5).A);
	}

	[TestMethod]
	public async Task AMissingLargestSizeHasNoFixAndASmallerSizeCannotMakeALargerOne()
	{
		LauncherIconCandidate candidate = await _icons.CheckAsync(UserFile("small.ico", IcoBytes((48, 1), (32, 2))));

		CollectionAssert.AreEqual(new[] { 256, 16 }, candidate.Problems.Select(static problem => problem.Size).ToArray());
		Assert.IsFalse(candidate.Problems[0].CanFix, "256 pixels would have to be made from 48.");
		Assert.IsTrue(candidate.Problems[1].CanFix);

		LauncherIconCandidate partly = candidate.AddMissingSizes();

		Assert.IsFalse(partly.IsReady);
		CollectionAssert.AreEqual(new[] { 256 }, partly.Problems.Select(static problem => problem.Size).ToArray());
		Assert.IsFalse(partly.CanAddMissingSizes);
		Assert.AreSame(partly, partly.AddMissingSizes());
	}

	[TestMethod]
	public async Task TheOptionalSizeIsKeptAndIsNeverRequired()
	{
		LauncherIconCandidate candidate = await _icons.CheckAsync(UserFile("all.ico", IcoBytes((256, 1), (48, 2), (32, 3), (24, 4), (16, 5))));

		Assert.IsTrue(candidate.IsReady);
		Assert.AreEqual(5, candidate.Images.Count);

		Project project = CreateProjectWithLauncher();

		_ = await _icons.UseAsync(() => project, candidate);

		Assert.IsTrue((await _icons.ReadAsync(() => project)).HasOptionalImage);
		Assert.IsFalse((await _icons.CheckAsync(UserFile("none.ico", IcoBytes((256, 1), (48, 2), (32, 3), (16, 5))))).Problems.Any(), "24 pixels are not required.");
	}

	[TestMethod]
	public async Task AFileThatIsNoIconIsUnreadable()
	{
		LauncherIconCandidate candidate = await _icons.CheckAsync(UserFile("notes.ico", "hello"u8.ToArray()));

		Assert.IsTrue(candidate.IsUnreadable);
		Assert.IsFalse(candidate.IsReady);
		Assert.AreEqual(0, candidate.Images.Count);
		Assert.AreSame(candidate, candidate.AddMissingSizes());
	}

	[TestMethod]
	public async Task ASignedLauncherIsNeverChangedAndTheReasonIsReported()
	{
		FixtureProject fixture = CreateFixtureWithLauncher();
		Project project = Documents.ProjectOf(fixture);
		string launcher = fixture.Absolute("PLAY.exe");

		_ = await _icons.ResetAsync(() => project);

		File.WriteAllBytes(launcher, Signed(File.ReadAllBytes(launcher)));

		byte[] before = Bytes(launcher);
		LauncherIconState state = await _icons.ReadAsync(() => project);

		Assert.IsTrue(state.IsSigned);
		Assert.IsFalse(state.CanChange);
		Assert.AreEqual(LauncherIconStatus.Ready, state.Status, "The icon is still shown.");

		LauncherIconException error = await Assert.ThrowsExceptionAsync<LauncherIconException>(() => _icons.ResetAsync(() => project));

		Assert.AreEqual(LauncherIconFailure.Signed, error.Failure);
		CollectionAssert.AreEqual(before, Bytes(launcher), "The launcher is as it was.");
	}

	[TestMethod]
	public void AProgramThatHasNoSectionCannotTakeAnIconWhichIsAFailureOfItsOwn()
	{
		byte[] program = File.ReadAllBytes(Path.Combine(RepositoryResources.TemplatesDirectory, "Shared", "PLAY.exe"));
		var icon = new IconImageSet([IconImage.FromBitmap(Picture(48, 41))]);

		// A program with no section at all has no resource section to write into.
		int header = BitConverter.ToInt32(program, 0x3C);

		program[header + 6] = 0;
		program[header + 7] = 0;

		LauncherIconException error = Assert.ThrowsException<LauncherIconException>(() => LauncherIconService.Replace(program, icon));

		Assert.AreEqual(LauncherIconFailure.CannotTakeIcon, error.Failure);
	}

	[TestMethod]
	public async Task TheSizesThatTheIconOfTheLauncherLacksAreMadeFromItsLargestImageAndWrittenBack()
	{
		FixtureProject fixture = CreateFixtureWithLauncher();
		Project project = Documents.ProjectOf(fixture);
		string launcher = fixture.Absolute("PLAY.exe");

		File.WriteAllBytes(launcher, ExecutableIconWriter.Replace(File.ReadAllBytes(launcher), new IconImageSet([IconImage.FromPng(Picture(256, 40)), IconImage.FromBitmap(Picture(48, 41))])));

		LauncherIconState lacking = await _icons.ReadAsync(() => project);

		CollectionAssert.AreEqual(new[] { 32, 16 }, lacking.Problems.Select(static problem => problem.Size).ToArray());
		Assert.IsTrue(lacking.Problems.All(static problem => problem.CanFix));

		LauncherIconChange change = await _icons.AddMissingSizesAsync(() => project);
		LauncherIconState state = await _icons.ReadAsync(() => project);

		CollectionAssert.AreEqual(new[] { 256, 48, 32, 16 }, SizesOf(state));
		Assert.AreEqual(0, state.Problems.Count);
		Assert.AreEqual(launcher, change.LauncherFile);

		await change.Undo.UndoAsync(() => project);

		CollectionAssert.AreEqual(new[] { 256, 48 }, SizesOf(await _icons.ReadAsync(() => project)), "Undo puts the icon that lacked the sizes back.");
	}

	[TestMethod]
	public async Task AnIconThatCannotBeCompletedOrWrittenIsRefusedWithItsReasonAndTheLauncherIsAsItWas()
	{
		FixtureProject fixture = CreateFixtureWithLauncher();
		Project project = Documents.ProjectOf(fixture);
		string launcher = fixture.Absolute("PLAY.exe");

		// A launcher that has no icon has no image to make the sizes from.
		byte[] before = Bytes(launcher);

		LauncherIconException none = await Assert.ThrowsExceptionAsync<LauncherIconException>(() => _icons.AddMissingSizesAsync(() => project));

		Assert.AreEqual(LauncherIconFailure.NotReady, none.Failure);

		// An icon without its 256 pixel image cannot get one from a smaller image.
		File.WriteAllBytes(launcher, ExecutableIconWriter.Replace(File.ReadAllBytes(launcher), new IconImageSet([IconImage.FromBitmap(Picture(48, 41))])));

		byte[] small = Bytes(launcher);
		LauncherIconException noLargest = await Assert.ThrowsExceptionAsync<LauncherIconException>(() => _icons.AddMissingSizesAsync(() => project));

		Assert.AreEqual(LauncherIconFailure.NotReady, noLargest.Failure);
		CollectionAssert.AreEqual(small, Bytes(launcher));

		// A signed launcher is never changed.
		File.WriteAllBytes(launcher, Signed(before));

		byte[] signed = Bytes(launcher);

		await Assert.ThrowsExceptionAsync<LauncherIconException>(() => _icons.AddMissingSizesAsync(() => project));

		CollectionAssert.AreEqual(signed, Bytes(launcher));
	}

	[TestMethod]
	public async Task ALauncherThatIsRunningIsNotChangedAndTheErrorSaysSo()
	{
		FixtureProject fixture = CreateFixtureWithLauncher();
		Project project = Documents.ProjectOf(fixture);
		string launcher = fixture.Absolute("PLAY.exe");
		byte[] before = Bytes(launcher);

		using (var held = new FileStream(launcher, FileMode.Open, FileAccess.Read, FileShare.None))
		{
			LauncherIconException error = await Assert.ThrowsExceptionAsync<LauncherIconException>(() => _icons.ResetAsync(() => project));

			Assert.IsTrue(error.Failure is LauncherIconFailure.WriteFailed or LauncherIconFailure.Unreadable);
		}

		CollectionAssert.AreEqual(before, Bytes(launcher));
	}

	[TestMethod]
	public async Task ALauncherThatCannotBeOpenedForTheSizesIsUnreadableAndNoOtherErrorReachesTheCaller()
	{
		FixtureProject fixture = CreateFixtureWithLauncher();
		Project project = Documents.ProjectOf(fixture);
		string launcher = fixture.Absolute("PLAY.exe");
		byte[] before = Bytes(launcher);

		using (var held = new FileStream(launcher, FileMode.Open, FileAccess.Read, FileShare.None))
		{
			LauncherIconException error = await Assert.ThrowsExceptionAsync<LauncherIconException>(() => _icons.AddMissingSizesAsync(() => project));

			Assert.AreEqual(LauncherIconFailure.Unreadable, error.Failure);
		}

		CollectionAssert.AreEqual(before, Bytes(launcher));
	}

	[TestMethod]
	public async Task UndoPutsTheOldImagesBackAndTheResetMakesTheDefaultAgain()
	{
		Project project = CreateProjectWithLauncher();
		byte[] ico = IcoBytes((256, 30), (48, 31), (32, 32), (16, 33));

		LauncherIconChange custom = await _icons.UseAsync(() => project, await _icons.CheckAsync(UserFile("custom.ico", ico)));
		LauncherIconState customState = await _icons.ReadAsync(() => project);

		Assert.IsFalse(customState.IsDefault);

		LauncherIconChange reset = await _icons.ResetAsync(() => project);

		Assert.IsTrue((await _icons.ReadAsync(() => project)).IsDefault);

		await reset.Undo.UndoAsync(() => project);

		LauncherIconState undone = await _icons.ReadAsync(() => project);

		Assert.IsFalse(undone.IsDefault);
		CollectionAssert.AreEqual(Images(customState), Images(undone));
		Assert.IsTrue(reset.Undo.IsDone);

		// The undo of the first change: the launcher had no icon, so the launcher as it was comes back.
		await custom.Undo.UndoAsync(() => project);

		Assert.AreEqual(LauncherIconStatus.NoIcon, (await _icons.ReadAsync(() => project)).Status);
	}

	[TestMethod]
	public async Task TheUndoOfALauncherThatHadNoIconDoesNotWriteTheOldLauncherOverOneThatAnUpdateReplaced()
	{
		FixtureProject fixture = CreateFixtureWithLauncher();
		Project project = Documents.ProjectOf(fixture);
		string launcher = fixture.Absolute("PLAY.exe");
		LauncherIconChange change = await _icons.ResetAsync(() => project);

		Assert.AreEqual(LauncherIconStatus.Ready, (await _icons.ReadAsync(() => project)).Status);

		// An update of the engine puts the new launcher of the program into the project.
		byte[] updated = [.. Bytes(launcher), 0x55, 0xAA];

		File.WriteAllBytes(launcher, updated);

		LauncherIconException error = await Assert.ThrowsExceptionAsync<LauncherIconException>(() => _icons.UndoAsync(() => project, change));

		Assert.AreEqual(LauncherIconFailure.ChangedSince, error.Failure);
		Assert.IsFalse(change.Undo.IsDone);
		CollectionAssert.AreEqual(updated, Bytes(launcher), "The new launcher is as the update left it: the old program is not written over it.");
	}

	[TestMethod]
	public async Task TheUndoOfALauncherThatHadNoIconStillWorksWhileTheFileIsTheOneThatTheChangeWrote()
	{
		FixtureProject fixture = CreateFixtureWithLauncher();
		Project project = Documents.ProjectOf(fixture);
		string launcher = fixture.Absolute("PLAY.exe");
		byte[] before = Bytes(launcher);
		LauncherIconChange change = await _icons.ResetAsync(() => project);

		await _icons.UndoAsync(() => project, change);

		Assert.IsTrue(change.Undo.IsDone);
		CollectionAssert.AreEqual(before, Bytes(launcher));
	}

	[TestMethod]
	public async Task TheUndoOfALauncherThatHadAnIconPutsTheImagesIntoTheUpdatedLauncherAsBefore()
	{
		FixtureProject fixture = CreateFixtureWithLauncher();
		Project project = Documents.ProjectOf(fixture);
		string launcher = fixture.Absolute("PLAY.exe");

		_ = await _icons.ResetAsync(() => project);

		LauncherIconChange custom = await _icons.UseAsync(() => project, await _icons.CheckAsync(UserFile("custom.ico", IcoBytes((256, 30), (48, 31), (32, 32), (16, 33)))));

		// An update puts a launcher with another icon there (a program that is not the one that the change wrote). A launcher that had an icon gets only the images back.
		File.WriteAllBytes(launcher, ExecutableIconWriter.Replace(Bytes(launcher), IcoCodec.Decode(IcoBytes((256, 50), (48, 51), (32, 52), (16, 53)))));

		await _icons.UndoAsync(() => project, custom);

		Assert.IsTrue(custom.Undo.IsDone);
		Assert.IsTrue((await _icons.ReadAsync(() => project)).IsDefault, "The images of before are back.");
	}

	[TestMethod]
	public async Task AnIconThatIsWrittenKeepsTheVersionResourceOfTheLauncher()
	{
		FixtureProject fixture = CreateFixtureWithLauncher();
		Project project = Documents.ProjectOf(fixture);

		_ = await _icons.ResetAsync(() => project);

		Assert.AreEqual("launch.exe", new TombIDE.Core.Launching.WindowsLauncherFiles().GetOriginalFileName(fixture.Absolute("PLAY.exe")));
	}

	[TestMethod]
	public async Task AWriteThatLookedAtTheProjectBeforeARenameOfItsFolderGoesToTheRenamedFolder()
	{
		FixtureProject fixture = CreateFixtureWithLauncher(name: "Before Rename");
		SessionOpenResult opened = await _manager.OpenAsync(fixture.TrprojPath);
		ProjectSession session = opened.Session ?? throw new AssertFailedException("The project did not open: " + opened.Status);
		Project stale = session.Project;

		_ = await session.RenameAsync(new ProjectRenamer(), "After Rename", renameFolder: true);

		_ = await _icons.ResetAsync(() => session.Project);

		Assert.IsFalse(Directory.Exists(stale.Root), "The write did not bring the old folder back.");
		Assert.IsTrue((await _icons.ReadAsync(() => session.Project)).IsDefault);
	}

	[TestMethod]
	public async Task TheLauncherIsFoundUnderTheNameTheUserGaveIt()
	{
		FixtureProject fixture = CreateFixtureWithLauncher();
		Project project = Documents.ProjectOf(fixture);

		File.Move(fixture.Absolute("PLAY.exe"), fixture.Absolute("Observatory.exe"));

		LauncherIconChange change = await _icons.ResetAsync(() => project);

		Assert.AreEqual(fixture.Absolute("Observatory.exe"), change.LauncherFile, ignoreCase: true);
		Assert.IsTrue((await _icons.ReadAsync(() => project)).IsDefault);
	}

	// The images of the icon of a state, as strings that tell the size and the pixels.
	private static string[] Images(LauncherIconState state)
		=> [.. state.Images.Select(static image => image.Width + "x" + image.Height + ":" + Convert.ToHexString(image.Pixels!.Pixels.Span[..64]))];

	// A program that carries a certificate table, as a signed one does: the security directory of its header points at a block after the image.
	private static byte[] Signed(byte[] program)
	{
		int header = BitConverter.ToInt32(program, 0x3C);
		int optional = header + 24;
		int directories = optional + (BitConverter.ToUInt16(program, optional) == 0x20B ? 112 : 96);
		int certificate = (program.Length + 7) & ~7;
		byte[] result = new byte[certificate + 16];

		program.CopyTo(result, 0);
		BitConverter.GetBytes(certificate).CopyTo(result, directories + 32);
		BitConverter.GetBytes(16).CopyTo(result, directories + 36);

		return result;
	}
}
