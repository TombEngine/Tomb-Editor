using TombIDE.Core.Engines;
using TombIDE.Core.Game;
using TombIDE.Core.Projects;
using TombIDE.Core.Tests.Support;
using EngineIds = TombIDE.Fixtures.EngineIds;

namespace TombIDE.Core.Tests.Game;

/// <summary>
/// The pictures of the Tomb Engine (plan step 8.2b): files of a fixed name, and pictures that <c>Gameflow.lua</c> names, with the information state of the intro image whose file no package
/// ships.
/// </summary>
[TestClass]
public class ImageSlotStoreTombEngineTests : ImageSlotStoreTestBase
{
	private static string GameflowOf(Project project)
		=> File.ReadAllText(GameWorkspace.Engine(project, "Scripts/Gameflow.lua"));

	[TestMethod]
	public async Task ANewProjectHoldsTheScreensAndTheLogoOfThePackage()
	{
		Project project = Game.CreateProject(EngineIds.Ten);

		ImageSlotState loading = await ReadAsync(project, "loading-screen");
		ImageSlotState title = await ReadAsync(project, "title-loading-screen");
		ImageSlotState logo = await ReadAsync(project, "title-logo");

		Assert.AreEqual(ImageSlotStatus.Default, loading.Status);
		Assert.AreEqual(GameWorkspace.Engine(project, "Screens/loading.png"), loading.PicturePath);
		Assert.AreEqual(ImageSlotStatus.Default, title.Status);
		Assert.AreEqual(@"Screens\main.png", title.ReferenceName);
		Assert.AreEqual(GameWorkspace.Engine(project, "Screens/main.png"), title.PicturePath);
		Assert.AreEqual(Path.Combine(project.ScriptDirectory, "Gameflow.lua"), title.ScriptFile);
		Assert.AreEqual(ImageSlotStatus.Default, logo.Status);
		Assert.AreEqual(new ImageSize(96, 24), logo.Info?.Size);
	}

	[TestMethod]
	public async Task TheIntroImageThatNoPackageShipsIsInformationAndNotAProblem()
	{
		Project project = Game.CreateProject(EngineIds.Ten);

		ImageSlotState intro = await ReadAsync(project, "intro-image");

		Assert.AreEqual(ImageSlotStatus.Missing, intro.Status);
		Assert.AreEqual(@"Screens\intro.jpg", intro.ReferenceName);
		Assert.IsTrue(intro.IsInformation);
		Assert.AreEqual(0, intro.CountedProblems.Count, "The page does not count it: a new project always has it.");
		Assert.IsFalse(intro.CanReset, "No package ships a picture for it.");
		Assert.IsTrue(intro.CanChoose);
	}

	[TestMethod]
	public async Task AJpegForTheIntroKeepsTheNameOfTheScriptAndAPngChangesItsExtension()
	{
		Project project = Game.CreateProject(EngineIds.Ten);
		string before = GameflowOf(project);

		ImageChange jpeg = await UseAsync(project, "intro-image", "intro.jpg", TestImages.Jpeg(TestImages.Gradient(128, 72)));

		Assert.AreEqual("Screens/intro.jpg", jpeg.File);
		Assert.AreEqual(before, GameflowOf(project), "The script already names a JPG.");
		Assert.AreEqual(ImageSlotStatus.Custom, (await ReadAsync(project, "intro-image")).Status);

		ImageChange png = await UseAsync(project, "intro-image", "intro.png", TestImages.Png(TestImages.Gradient(128, 72)));

		Assert.AreEqual(@"Screens\intro.png", png.ReferenceName);
		Assert.AreEqual(before.Replace(@"Screens\\intro.jpg", @"Screens\\intro.png"), GameflowOf(project));

		await png.Undo.UndoAsync(() => project, Scripts);

		Assert.AreEqual(before, GameflowOf(project));
	}

	[TestMethod]
	public async Task AnIntroImageThatTheScriptLacksIsNotSetAndChoosingOneAddsTheCall()
	{
		Project project = Game.CreateProject(EngineIds.Ten);
		string gameflow = GameWorkspace.Engine(project, "Scripts/Gameflow.lua");
		string without = string.Join("\n", File.ReadAllText(gameflow).Replace("\r\n", "\n").Split('\n').Where(static line => !line.StartsWith("Flow.SetIntroImagePath", StringComparison.Ordinal)));

		File.WriteAllText(gameflow, without);

		ImageSlotState notSet = await ReadAsync(project, "intro-image");

		Assert.AreEqual(ImageSlotStatus.NotSet, notSet.Status);
		Assert.IsTrue(notSet.CanChoose);

		ImageChange change = await UseAsync(project, "intro-image", "mine.png", TestImages.Png(TestImages.Gradient(128, 72)));

		Assert.AreEqual(@"Screens\intro.png", change.ReferenceName);
		StringAssert.Contains(File.ReadAllText(gameflow), "Flow.SetIntroImagePath(\"Screens\\\\intro.png\")");
		Assert.IsTrue(File.Exists(GameWorkspace.Engine(project, "Screens/intro.png")));

		await change.Undo.UndoAsync(() => project, Scripts);

		Assert.AreEqual(without, File.ReadAllText(gameflow));
		Assert.IsFalse(File.Exists(GameWorkspace.Engine(project, "Screens/intro.png")));
	}

	[TestMethod]
	public async Task ThePictureOfTheTitleLevelIsWrittenWithItsNewTypeAndResetPutsTheNameBack()
	{
		Project project = Game.CreateProject(EngineIds.Ten);
		string before = GameflowOf(project);

		ImageChange change = await UseAsync(project, "title-loading-screen", "title.jpg", TestImages.Jpeg(TestImages.Gradient(192, 108)));

		Assert.AreEqual(@"Screens\main.jpg", change.ReferenceName);
		Assert.IsTrue(File.Exists(GameWorkspace.Engine(project, "Screens/main.jpg")));
		Assert.IsTrue(File.Exists(GameWorkspace.Engine(project, "Screens/main.png")), "The picture of the package stays.");
		StringAssert.Contains(GameflowOf(project), @"title.loadScreenFile = ""Screens\\main.jpg""");

		ImageChange reset = await Store.ResetAsync(() => project, Slot(project, "title-loading-screen"), Scripts);

		Assert.AreEqual(@"Screens\main.png", reset.ReferenceName);
		Assert.AreEqual(before, GameflowOf(project));
		CollectionAssert.AreEqual(GameWorkspace.TenMainPng, Bytes(GameWorkspace.Engine(project, "Screens/main.png")));
		Assert.AreEqual(ImageSlotStatus.Default, (await ReadAsync(project, "title-loading-screen")).Status);
	}

	[TestMethod]
	public async Task TheLoadingScreenIsAlwaysAPngBecauseTheEngineReadsItUnderThatName()
	{
		Project project = Game.CreateProject(EngineIds.Ten);

		ImageChange change = await UseAsync(project, "loading-screen", "loading.jpg", TestImages.Jpeg(TestImages.Gradient(192, 108)));

		Assert.AreEqual("Screens/loading.png", change.File);
		Assert.AreEqual(ImageFileFormat.Png, ImageDecoder.Sniff(Bytes(GameWorkspace.Engine(project, "Screens/loading.png"))));
		Assert.IsFalse(File.Exists(GameWorkspace.Engine(project, "Screens/loading.jpg")));
	}

	[TestMethod]
	public async Task TheLogoKeepsItsAlphaAndBecomesAPngWhenItIsAnotherType()
	{
		Project project = Game.CreateProject(EngineIds.Ten);
		byte[] logo = TestImages.Png(TestImages.Gradient(300, 80, alpha: 90));

		_ = await UseAsync(project, "title-logo", "logo.png", logo);

		CollectionAssert.AreEqual(logo, Bytes(GameWorkspace.Engine(project, "Textures/Logo.png")));

		_ = await UseAsync(project, "title-logo", "logo.webp", TestImages.Webp(TestImages.Gradient(300, 80)));

		Assert.AreEqual(ImageFileFormat.Png, ImageDecoder.Sniff(Bytes(GameWorkspace.Engine(project, "Textures/Logo.png"))));

		_ = await Store.ResetAsync(() => project, Slot(project, "title-logo"), Scripts);

		CollectionAssert.AreEqual(GameWorkspace.TenLogoPng, Bytes(GameWorkspace.Engine(project, "Textures/Logo.png")));
	}

	[TestMethod]
	public async Task AScriptThatIsNotThereMakesTheSlotSayWhichScriptIsMissing()
	{
		Project project = Game.CreateProject(EngineIds.Ten);

		File.Delete(GameWorkspace.Engine(project, "Scripts/Gameflow.lua"));

		ImageSlotState state = await ReadAsync(project, "title-loading-screen");

		Assert.AreEqual(ImageSlotStatus.ScriptMissing, state.Status);
		Assert.IsFalse(state.CanChoose);
		Assert.IsFalse(state.CanReset);
		Assert.AreEqual(ImageProblemKind.ScriptMissing, state.Problems.Single().Kind);
		Assert.AreEqual(ImageSlotStatus.Default, (await ReadAsync(project, "loading-screen")).Status, "The slots that are files do not need the script.");
	}

	[TestMethod]
	public async Task ANameThatLeadsOutOfTheEngineFolderIsNoPictureOfTheProject()
	{
		Project project = Game.CreateProject(EngineIds.Ten);
		string gameflow = GameWorkspace.Engine(project, "Scripts/Gameflow.lua");
		string outside = Path.Combine(Game.Workspace.Root, "outside.png");

		File.WriteAllBytes(outside, GameWorkspace.TenMainPng);
		File.WriteAllText(gameflow, File.ReadAllText(gameflow).Replace(@"Screens\\main.png", @"..\\..\\outside.png"));

		ImageSlotState state = await ReadAsync(project, "title-loading-screen");

		Assert.AreEqual(ImageSlotStatus.Missing, state.Status, "The file that the name leads to is not read.");
	}
}
