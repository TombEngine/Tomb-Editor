using TombIDE.Core.Engines;
using TombIDE.Core.Game;
using TombIDE.Core.Projects;
using TombIDE.Core.Tests.Support;
using EngineIds = TombIDE.Fixtures.EngineIds;

namespace TombIDE.Core.Tests.Game;

/// <summary>
/// The pictures of the TRX games (plan step 8.2b, decisions Q3 and Q4): the game flow names them, a picture of another type is written next to the original and the name is changed, and
/// the versions for other screen shapes keep the file name of the picture.
/// </summary>
[TestClass]
public class ImageSlotStoreTrxTests : ImageSlotStoreTestBase
{
	private static string GameflowOf(Project project)
		=> File.ReadAllText(GameWorkspace.Engine(project, "cfg/tr1/gameflow.json5"));

	[TestMethod]
	[DataRow(EngineIds.Tr1x, "legal.webp", "title.webp")]
	[DataRow(EngineIds.Tr2x, "legal_eu.webp", "title_eu.webp")]
	[DataRow(EngineIds.Tr3x, "legal_eu.webp", "title_eu.webp")]
	public async Task ANewProjectHoldsThePicturesTheGameFlowNames(string engine, string legal, string menu)
	{
		Project project = Game.CreateProject(engine);

		ImageSlotState legalState = await ReadAsync(project, "legal-screen");
		ImageSlotState menuState = await ReadAsync(project, "menu-image");

		Assert.AreEqual(ImageSlotStatus.Default, legalState.Status);
		Assert.AreEqual(legal, legalState.ReferenceName);
		Assert.AreEqual(GameWorkspace.Engine(project, "data/images/" + legal), legalState.PicturePath);
		Assert.AreEqual(new ImageSize(160, 90), legalState.Info?.Size);
		Assert.AreEqual(ImageFileFormat.Webp, legalState.Info?.Format);
		Assert.IsFalse(legalState.CanReset);
		Assert.IsFalse(legalState.CanUseBlank, "The game has no blank for these pictures.");
		Assert.AreEqual(0, legalState.Versions.Count);

		Assert.AreEqual(ImageSlotStatus.Default, menuState.Status);
		Assert.AreEqual(menu, menuState.ReferenceName);
	}

	[TestMethod]
	public async Task APictureOfTheSameTypeReplacesTheFileUnderItsName()
	{
		Project project = Game.CreateProject(EngineIds.Tr1x);
		byte[] webp = TestImages.Webp(TestImages.Gradient(320, 180, blue: 99));

		ImageChange change = await UseAsync(project, "legal-screen", "mine.webp", webp);

		CollectionAssert.AreEqual(webp, Bytes(GameWorkspace.Engine(project, "data/images/legal.webp")));
		Assert.AreEqual("legal.webp", change.ReferenceName);
		Assert.AreEqual("data/images/legal.webp", change.File);
		StringAssert.Contains(GameflowOf(project), "\"path\": \"legal.webp\"", "The script is not touched.");
		Assert.AreEqual(ImageSlotStatus.Custom, (await ReadAsync(project, "legal-screen")).Status);
	}

	[TestMethod]
	public async Task APictureOfAnotherTypeIsWrittenNextToTheOriginalAndTheNameInTheGameFlowChanges()
	{
		Project project = Game.CreateProject(EngineIds.Tr1x);
		string before = GameflowOf(project);
		byte[] png = TestImages.Png(TestImages.Gradient(400, 300, blue: 55));

		ImageChange change = await UseAsync(project, "legal-screen", "observatory.png", png);

		Assert.AreEqual("legal.png", change.ReferenceName);
		Assert.AreEqual("data/images/legal.png", change.File);
		CollectionAssert.AreEqual(png, Bytes(GameWorkspace.Engine(project, "data/images/legal.png")), "A PNG is copied as it is.");
		CollectionAssert.AreEqual(GameWorkspace.LegalPicture, Bytes(GameWorkspace.Engine(project, "data/images/legal.webp")), "The picture of the package is never deleted or encoded.");
		Assert.AreEqual(before.Replace("\"legal.webp\"", "\"legal.png\""), GameflowOf(project), "Only the one name changed.");

		ImageSlotState state = await ReadAsync(project, "legal-screen");

		Assert.AreEqual(ImageSlotStatus.Custom, state.Status);
		Assert.AreEqual("legal.png", state.ReferenceName);
		Assert.AreEqual(new ImageSize(400, 300), state.Info?.Size);
		Assert.AreEqual(0, state.Problems.Count, "A picture of another shape is not a problem: the game keeps its shape.");
		Assert.IsTrue(state.CanReset);

		// Undo takes the name and the file back.
		await change.Undo.UndoAsync(() => project, Scripts);

		Assert.AreEqual(before, GameflowOf(project));
		Assert.IsFalse(File.Exists(GameWorkspace.Engine(project, "data/images/legal.png")));
		Assert.AreEqual(ImageSlotStatus.Default, (await ReadAsync(project, "legal-screen")).Status);
	}

	[TestMethod]
	public async Task ResetBringsTheNameAndThePictureOfThePackageBackAndKeepsTheUsersFile()
	{
		Project project = Game.CreateProject(EngineIds.Tr2x);
		string before = File.ReadAllText(GameWorkspace.Engine(project, "cfg/tr2/gameflow.json5"));

		_ = await UseAsync(project, "menu-image", "observatory_menu.jpg", TestImages.Jpeg(TestImages.Gradient(300, 200)));

		Assert.AreEqual("title_eu.jpg", (await ReadAsync(project, "menu-image")).ReferenceName);

		ImageChange reset = await Store.ResetAsync(() => project, Slot(project, "menu-image"), Scripts);

		Assert.AreEqual("title_eu.webp", reset.ReferenceName);
		Assert.AreEqual(before, File.ReadAllText(GameWorkspace.Engine(project, "cfg/tr2/gameflow.json5")));
		Assert.AreEqual(ImageSlotStatus.Default, (await ReadAsync(project, "menu-image")).Status);
		Assert.IsTrue(File.Exists(GameWorkspace.Engine(project, "data/images/title_eu.jpg")), "The picture that the user chose stays in the folder.");

		// And Undo of the reset names the user's picture again.
		await reset.Undo.UndoAsync(() => project, Scripts);

		Assert.AreEqual("title_eu.jpg", (await ReadAsync(project, "menu-image")).ReferenceName);
	}

	[TestMethod]
	public async Task AResetRestoresAPictureThatTheUserOverwroteUnderTheNameOfThePackage()
	{
		Project project = Game.CreateProject(EngineIds.Tr1x);

		_ = await UseAsync(project, "legal-screen", "mine.webp", TestImages.Webp(TestImages.Gradient(64, 64)));

		_ = await Store.ResetAsync(() => project, Slot(project, "legal-screen"), Scripts);

		CollectionAssert.AreEqual(GameWorkspace.LegalPicture, Bytes(GameWorkspace.Engine(project, "data/images/legal.webp")));
	}

	[TestMethod]
	public async Task ThePictureIsLookedForUnderTheSameNameWithAnotherExtensionLikeTheGameDoes()
	{
		Project project = Game.CreateProject(EngineIds.Tr1x);

		File.Delete(GameWorkspace.Engine(project, "data/images/legal.webp"));
		File.WriteAllBytes(GameWorkspace.Engine(project, "data/images/legal.png"), TestImages.Png(TestImages.Gradient(80, 45)));

		ImageSlotState state = await ReadAsync(project, "legal-screen");

		Assert.AreEqual(GameWorkspace.Engine(project, "data/images/legal.png"), state.PicturePath);
		Assert.AreEqual("legal.webp", state.ReferenceName, "The script still names the WEBP.");
		Assert.AreEqual(ImageSlotStatus.Custom, state.Status);
	}

	[TestMethod]
	public async Task APictureThatTheGameFlowNamesAndTheProjectLacksIsMissingAndResetFixesIt()
	{
		Project project = Game.CreateProject(EngineIds.Tr1x);

		File.Delete(GameWorkspace.Engine(project, "data/images/title.webp"));

		ImageSlotState state = await ReadAsync(project, "menu-image");

		Assert.AreEqual(ImageSlotStatus.Missing, state.Status);
		Assert.AreEqual("title.webp", state.ReferenceName);
		Assert.AreEqual(ImageProblemKind.Missing, state.CountedProblems.Single().Kind);
		Assert.AreEqual("title.webp", state.Problems.Single().FileName);

		_ = await Store.ResetAsync(() => project, Slot(project, "menu-image"), Scripts);

		Assert.AreEqual(ImageSlotStatus.Default, (await ReadAsync(project, "menu-image")).Status);
	}

	[TestMethod]
	public async Task AMenuImageThatTheGameFlowLeavesOutIsNotSetAndChoosingOneAddsTheNameAndUndoRemovesIt()
	{
		Project project = Game.CreateProject(EngineIds.Tr1x);
		string gameflow = GameWorkspace.Engine(project, "cfg/tr1/gameflow.json5");
		string before = File.ReadAllText(gameflow);

		File.WriteAllText(gameflow, before.Replace("    \"main_menu_picture\": \"title.webp\",\r\n", string.Empty).Replace("    \"main_menu_picture\": \"title.webp\",\n", string.Empty));

		string withoutMenu = File.ReadAllText(gameflow);
		ImageSlotState notSet = await ReadAsync(project, "menu-image");

		Assert.AreEqual(ImageSlotStatus.NotSet, notSet.Status);
		Assert.IsTrue(notSet.CanChoose);
		Assert.AreEqual(0, notSet.Problems.Count, "The slot may be left out: the title level shows behind the menu.");

		ImageChange change = await UseAsync(project, "menu-image", "menu.png", TestImages.Png(TestImages.Gradient(160, 90)));

		Assert.AreEqual("title.png", change.ReferenceName, "The name follows the picture of the package.");
		Assert.AreEqual("title.png", (await ReadAsync(project, "menu-image")).ReferenceName);
		StringAssert.Contains(File.ReadAllText(gameflow), "\"main_menu_picture\": \"title.png\"");
		Assert.IsTrue(File.Exists(GameWorkspace.Engine(project, "data/images/title.png")));

		await change.Undo.UndoAsync(() => project, Scripts);

		Assert.AreEqual(withoutMenu, File.ReadAllText(gameflow));
		Assert.IsFalse(File.Exists(GameWorkspace.Engine(project, "data/images/title.png")));
	}

	[TestMethod]
	public async Task ALegalScreenThatTheGameFlowLeavesOutCannotBeChosenAndAnAttemptWritesNothing()
	{
		Project project = Game.CreateProject(EngineIds.Tr1x);
		string gameflow = GameWorkspace.Engine(project, "cfg/tr1/gameflow.json5");

		File.WriteAllText(gameflow, "{ \"title\": { \"sequence\": [ { \"type\": \"exit_to_title\" } ] } }");

		ImageSlotState state = await ReadAsync(project, "legal-screen");

		Assert.AreEqual(ImageSlotStatus.NotSet, state.Status);
		Assert.IsFalse(state.CanChoose);

		string[] before = Scenarios.Snapshot(project.EngineRoot);
		ImageSlot slot = Slot(project, "legal-screen");
		ImageCandidate candidate = await Store.CheckAsync(() => project, slot, UserFile("legal.png", TestImages.Png(TestImages.Gradient(160, 90))));
		ImageSlotException error = await Assert.ThrowsExceptionAsync<ImageSlotException>(() => Store.UseAsync(() => project, slot, candidate, Scripts));

		Assert.AreEqual(ImageSlotProblem.ScriptNotChanged, error.Problem);
		CollectionAssert.AreEqual(before, Scenarios.Snapshot(project.EngineRoot), "The file that was written is gone again.");
	}

	[TestMethod]
	public async Task AProjectOfTheOtherLayoutKeepsItsPicturesAndItsGameFlowInTheFolderOfTheGame()
	{
		Project project = Game.CreateProject(EngineIds.Tr1x);
		string engine = project.EngineRoot;

		// Move the game flow and the pictures to games/tr1-custom, as the template of the TRX repository has them.
		string custom = Path.Combine(engine, "games", "tr1-custom");

		_ = Directory.CreateDirectory(Path.Combine(custom, "images"));
		File.Move(Path.Combine(engine, "cfg", "tr1", "gameflow.json5"), Path.Combine(custom, "gameflow.json5"));
		File.Move(Path.Combine(engine, "data", "images", "legal.webp"), Path.Combine(custom, "images", "legal.webp"));
		File.Move(Path.Combine(engine, "data", "images", "title.webp"), Path.Combine(custom, "images", "title.webp"));

		ImageSlotState state = await ReadAsync(project, "legal-screen");

		Assert.AreEqual(ImageSlotStatus.Default, state.Status);
		Assert.AreEqual(Path.Combine(custom, "images", "legal.webp"), state.PicturePath);
		Assert.AreEqual(Path.Combine(custom, "gameflow.json5"), state.ScriptFile);

		_ = await UseAsync(project, "legal-screen", "mine.png", TestImages.Png(TestImages.Gradient(160, 90)));

		Assert.IsTrue(File.Exists(Path.Combine(custom, "images", "legal.png")), "The picture is written next to the one that the game flow of this layout names.");
		StringAssert.Contains(File.ReadAllText(Path.Combine(custom, "gameflow.json5")), "\"legal.png\"");
	}

	[TestMethod]
	public async Task APictureThatIsInTheSharedFolderIsFoundWhenTheFolderOfTheGameLacksIt()
	{
		Project project = Game.CreateProject(EngineIds.Tr1x);
		string engine = project.EngineRoot;
		string custom = Path.Combine(engine, "games", "tr1-custom");

		_ = Directory.CreateDirectory(Path.Combine(custom, "images"));
		File.Move(Path.Combine(engine, "cfg", "tr1", "gameflow.json5"), Path.Combine(custom, "gameflow.json5"));

		ImageSlotState state = await ReadAsync(project, "legal-screen");

		Assert.AreEqual(GameWorkspace.Engine(project, "data/images/legal.webp"), state.PicturePath, "The game looks in its own folder, and then in data/images.");
	}

	[TestMethod]
	public async Task AVersionOfTheSameTypeIsWrittenInTheFolderOfItsShapeUnderTheNameOfThePicture()
	{
		Project project = Game.CreateProject(EngineIds.Tr1x);
		ImageSlot slot = Slot(project, "legal-screen");
		byte[] version = TestImages.Webp(TestImages.Gradient(120, 90, blue: 66));

		ImageCandidate candidate = await Store.CheckVersionAsync(() => project, slot, ScreenShape.FourByThree, UserFile("legal 4x3.webp", version));

		Assert.IsTrue(candidate.IsReady);

		ImageChange change = await Store.AddVersionAsync(() => project, slot, ScreenShape.FourByThree, candidate, Scripts);

		Assert.AreEqual(ImageChangeKind.VersionAdded, change.Kind);
		Assert.AreEqual("data/images/4x3/legal.webp", change.File);
		CollectionAssert.AreEqual(version, Bytes(GameWorkspace.Engine(project, "data/images/4x3/legal.webp")));

		ImageSlotState state = await ReadAsync(project, "legal-screen");

		Assert.AreEqual(1, state.Versions.Count);
		Assert.AreEqual(ScreenShape.FourByThree, state.Versions[0].Shape);
		Assert.IsTrue(state.Versions[0].IsOffered);
		Assert.AreEqual(0, state.Problems.Count);

		// Remove it: the file goes to the recycle bin, and Undo brings it back.
		ImageChange? removed = await Store.RemoveVersionAsync(() => project, slot, ScreenShape.FourByThree);

		Assert.IsNotNull(removed);
		Assert.AreEqual(1, Recycler.Recycled.Count);
		Assert.AreEqual(0, (await ReadAsync(project, "legal-screen")).Versions.Count);

		await removed.Undo.UndoAsync(() => project, Scripts);

		CollectionAssert.AreEqual(version, Bytes(GameWorkspace.Engine(project, "data/images/4x3/legal.webp")));
		Assert.IsNull(await Store.RemoveVersionAsync(() => project, slot, ScreenShape.SixteenByTen), "There is no such version.");
	}

	[TestMethod]
	public async Task AVersionThatIsAPngForAWebpPictureNeedsBothSavedAsPngAndTheFixDoesIt()
	{
		Project project = Game.CreateProject(EngineIds.Tr1x);
		ImageSlot slot = Slot(project, "legal-screen");
		string before = GameflowOf(project);

		ImageCandidate candidate = await Store.CheckVersionAsync(() => project, slot, ScreenShape.FourByThree, UserFile("v.png", TestImages.Png(TestImages.Gradient(120, 90, blue: 11))));

		Assert.AreEqual(ImageProblemKind.VersionFileName, candidate.Problems.Single().Kind);

		ImageChange change = await Store.AddVersionAsync(() => project, slot, ScreenShape.FourByThree, candidate.ApplyDefaultFixes(), Scripts);

		Assert.AreEqual("legal.png", change.ReferenceName);
		Assert.IsTrue(File.Exists(GameWorkspace.Engine(project, "data/images/legal.png")), "The picture itself is saved as a PNG.");
		Assert.IsTrue(File.Exists(GameWorkspace.Engine(project, "data/images/4x3/legal.png")));
		Assert.AreEqual(before.Replace("\"legal.webp\"", "\"legal.png\""), GameflowOf(project));
		Assert.IsTrue(File.Exists(GameWorkspace.Engine(project, "data/images/legal.webp")), "The WEBP of the package is not deleted.");

		ImageSlotState state = await ReadAsync(project, "legal-screen");

		Assert.AreEqual(ImageFileFormat.Png, state.Info?.Format);
		Assert.AreEqual(1, state.Versions.Count);

		await change.Undo.UndoAsync(() => project, Scripts);

		Assert.AreEqual(before, GameflowOf(project));
		Assert.IsFalse(File.Exists(GameWorkspace.Engine(project, "data/images/legal.png")));
		Assert.IsFalse(File.Exists(GameWorkspace.Engine(project, "data/images/4x3/legal.png")));
	}

	[TestMethod]
	public async Task AVersionThatIsNotNearItsShapeNeedsTheCropAndTheCropIsWritten()
	{
		Project project = Game.CreateProject(EngineIds.Tr1x);
		ImageSlot slot = Slot(project, "legal-screen");

		// Make the picture a PNG first, so that a cropped picture can be the same type.
		_ = await UseAsync(project, "legal-screen", "m.png", TestImages.Png(TestImages.Gradient(160, 90)));

		ImageCandidate candidate = await Store.CheckVersionAsync(() => project, slot, ScreenShape.FourByThree, UserFile("wide.png", TestImages.Png(TestImages.Gradient(1600, 900))));

		Assert.AreEqual(ImageProblemKind.VersionShape, candidate.Problems.Single().Kind);

		_ = await Store.AddVersionAsync(() => project, slot, ScreenShape.FourByThree, candidate.ApplyDefaultFixes(), Scripts);

		Assert.AreEqual(new ImageSize(1200, 900), Info(Bytes(GameWorkspace.Engine(project, "data/images/4x3/legal.png"))).Size);
	}

	[TestMethod]
	public async Task APictureOfAnotherTypeTakesItsVersionsAlongAsPngFiles()
	{
		Project project = Game.CreateProject(EngineIds.Tr1x);
		ImageSlot slot = Slot(project, "legal-screen");
		byte[] webpVersion = TestImages.Webp(TestImages.Gradient(120, 90, blue: 22));

		_ = await Store.AddVersionAsync(() => project, slot, ScreenShape.FourByThree, await Store.CheckVersionAsync(() => project, slot, ScreenShape.FourByThree, UserFile("v.webp", webpVersion)), Scripts);

		ImageCandidate candidate = await Store.CheckAsync(() => project, slot, UserFile("new.png", TestImages.Png(TestImages.Gradient(160, 90))));

		Assert.IsTrue(candidate.IsReady, "A PNG picture can carry a WEBP version along: it is made a PNG.");

		_ = await Store.UseAsync(() => project, slot, candidate, Scripts);

		Assert.AreEqual(ImageFileFormat.Png, ImageDecoder.Sniff(Bytes(GameWorkspace.Engine(project, "data/images/4x3/legal.png"))));
		CollectionAssert.AreEqual(webpVersion, Bytes(GameWorkspace.Engine(project, "data/images/4x3/legal.webp")), "The old version stays.");

		ImageSlotState state = await ReadAsync(project, "legal-screen");

		Assert.AreEqual("legal.png", state.ReferenceName);
		Assert.AreEqual(1, state.Versions.Count);
	}

	[TestMethod]
	public async Task APictureThatWouldBeAWebpAsksForPngWhenItHasAPngVersion()
	{
		Project project = Game.CreateProject(EngineIds.Tr1x);
		ImageSlot slot = Slot(project, "legal-screen");

		// The picture is a PNG with a PNG version.
		_ = await UseAsync(project, "legal-screen", "m.png", TestImages.Png(TestImages.Gradient(160, 90)));
		_ = await Store.AddVersionAsync(() => project, slot, ScreenShape.FourByThree, await Store.CheckVersionAsync(() => project, slot, ScreenShape.FourByThree, UserFile("v.png", TestImages.Png(TestImages.Gradient(120, 90)))), Scripts);

		ImageCandidate webp = await Store.CheckAsync(() => project, slot, UserFile("w.webp", TestImages.Webp(TestImages.Gradient(160, 90))));

		Assert.AreEqual(ImageProblemKind.VersionFileName, webp.Problems.Single().Kind);
		await Assert.ThrowsExceptionAsync<ImageSlotException>(() => Store.UseAsync(() => project, slot, webp, Scripts));
	}

	[TestMethod]
	public async Task AFolderNamedAfterAShapeIsListedWhateverTheShapeIsAndAnOddOneIsNotOffered()
	{
		Project project = Game.CreateProject(EngineIds.Tr1x);
		string images = GameWorkspace.Engine(project, "data/images");

		_ = Directory.CreateDirectory(Path.Combine(images, "5x4"));
		File.WriteAllBytes(Path.Combine(images, "5x4", "legal.webp"), TestImages.Webp(TestImages.Gradient(100, 80)));
		_ = Directory.CreateDirectory(Path.Combine(images, "16x10"));
		File.WriteAllBytes(Path.Combine(images, "16x10", "other.webp"), TestImages.Webp(TestImages.Gradient(160, 100)));
		_ = Directory.CreateDirectory(Path.Combine(images, "thumbs"));
		File.WriteAllBytes(Path.Combine(images, "thumbs", "legal.webp"), TestImages.Webp(TestImages.Gradient(16, 9)));

		ImageSlotState state = await ReadAsync(project, "legal-screen");

		Assert.AreEqual(1, state.Versions.Count, "A folder with no picture of that name, and a folder that is no shape, are no versions.");
		Assert.AreEqual(new ScreenShape(5, 4), state.Versions[0].Shape);
		Assert.IsFalse(state.Versions[0].IsOffered, "The game uses it, but the page offers 4:3 and 16:10.");
	}

	[TestMethod]
	public async Task AVersionThatIsNotNearItsFolderIsReportedWithNoFix()
	{
		Project project = Game.CreateProject(EngineIds.Tr1x);
		string images = GameWorkspace.Engine(project, "data/images");

		_ = Directory.CreateDirectory(Path.Combine(images, "4x3"));
		File.WriteAllBytes(Path.Combine(images, "4x3", "legal.webp"), TestImages.Webp(TestImages.Gradient(160, 90)));

		ImageSlotState state = await ReadAsync(project, "legal-screen");
		ImageProblem problem = state.Problems.Single();

		Assert.AreEqual(ImageProblemKind.VersionShape, problem.Kind);
		Assert.AreEqual(ScreenShape.FourByThree, problem.Shape);
		Assert.IsFalse(problem.HasFix, "A file that the user put there is not changed.");
	}

	[TestMethod]
	public async Task ThePictureOfAVersionCanBeLoadedForThePreview()
	{
		Project project = Game.CreateProject(EngineIds.Tr1x);
		ImageSlot slot = Slot(project, "legal-screen");
		byte[] version = TestImages.Webp(TestImages.Gradient(120, 90));

		_ = await Store.AddVersionAsync(() => project, slot, ScreenShape.FourByThree, await Store.CheckVersionAsync(() => project, slot, ScreenShape.FourByThree, UserFile("v.webp", version)), Scripts);

		ImageSlotState state = await ReadAsync(project, "legal-screen");
		DecodedImage? loaded = await Store.LoadVersionAsync(state.Versions[0]);
		DecodedImage? main = await Store.LoadPictureAsync(() => project, slot);

		Assert.AreEqual(120, loaded?.Width);
		Assert.AreEqual(160, main?.Width);
	}
}
