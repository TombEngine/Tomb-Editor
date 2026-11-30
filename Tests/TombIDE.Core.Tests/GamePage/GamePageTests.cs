using Nickelony.Toolkit.Imaging;
using Nickelony.Toolkit.NativeIcons;
using TombIDE.Core.Engines;
using TombIDE.Core.Game;
using TombIDE.Core.Tests.Support;
using TombIDE.Presentation.Game;
using TombIDE.Presentation.Shell.Commands;
using TombIDE.Presentation.Shell.Notices;
using TombIDE.Presentation.Shell.Pages;
using EngineIds = TombIDE.Fixtures.EngineIds;

namespace TombIDE.Core.Tests.GamePage;

/// <summary>
/// The Game page as a whole (plan step 8.2d, design U01, U05, U11, U13): its four sections and the jump bar, the problems that count and F8, the status bar count, the commands of the
/// Command Center, and a page that cannot be left while it writes.
/// </summary>
[TestClass]
public class GamePageTests
{
	private GamePageHarness _harness = null!;

	[TestInitialize]
	public void CreateHarness()
		=> _harness = new GamePageHarness();

	[TestCleanup]
	public void DisposeHarness()
		=> _harness.Dispose();

	[TestMethod]
	public async Task ThePageHasTheFourSectionsInOrderAndItsHeadingTexts()
	{
		GamePageViewModel page = await _harness.OpenAsync(EngineIds.Trng);

		CollectionAssert.AreEqual(
			new[] { GameSectionIds.Project, GameSectionIds.Icon, GameSectionIds.Splash, GameSectionIds.Images },
			page.VisibleSections.Select(static section => section.Id).ToArray());
		Assert.AreEqual("TombIDE.Shell.Modes.Game.Title", page.Title);
		Assert.AreEqual("TombIDE.Shell.Game.Context", page.Context);
		Assert.AreEqual("TombIDE.Shell.Game.Icon.Title", page.Icon.Title);
		Assert.AreEqual("TombIDE.Shell.Game.Images.Guide", page.Images.Guide);
		Assert.IsFalse(page.Splash.IsDetailsOpen, "The details are closed until the user opens them.");
		Assert.IsTrue(page.Sections.All(static section => section.JumpCommand is not null));
	}

	[TestMethod]
	public async Task AJumpAsksTheViewToBringTheSectionIntoViewAndTheViewTakesTheRequest()
	{
		GamePageViewModel page = await _harness.OpenAsync(EngineIds.Trng);

		page.Splash.JumpCommand!.Execute(null);

		Assert.AreEqual(new GameScrollRequest(GameSectionIds.Splash), page.ScrollRequest);

		page.ConsumeScrollRequest();

		Assert.IsNull(page.ScrollRequest);

		page.SetCurrentSection(GameSectionIds.Icon);

		Assert.IsTrue(page.Icon.IsCurrent);
		Assert.IsFalse(page.Project.IsCurrent);

		page.SetCurrentSection(GameSectionIds.Images);

		Assert.IsFalse(page.Icon.IsCurrent, "One item of the jump bar is underlined.");
		Assert.IsTrue(page.Images.IsCurrent);
	}

	[TestMethod]
	public async Task TheProblemsOfEverySectionCountAndTheStatusBarShowsTheTotal()
	{
		GamePageViewModel page = await _harness.OpenAsync(EngineIds.Trng);

		Assert.AreEqual(0, page.ProblemCount);
		Assert.IsFalse(_harness.Parts.StatusBar.HasPageProblems, "A problem count appears only when there is a problem.");

		// The icon lacks two sizes, and a logo of the wrong size waits for a fix.
		WriteIconWithoutSmallSizes();
		await page.RefreshAsync();
		await _harness.Slot("title-logo").ChooseFileAsync(_harness.UserFile("logo.png", TestImages.Png(TestImages.Solid(1024, 512, 10, 120, 200, 255))));

		Assert.AreEqual(1, page.Icon.ProblemCount, "The icon is one problem, whatever number of sizes it lacks.");
		Assert.AreEqual(1, page.Images.ProblemCount);
		Assert.AreEqual(2, page.ProblemCount);
		Assert.AreEqual("TombIDE.Shell.StatusBar.Problems(2)", _harness.Parts.StatusBar.PageProblemText);
		CollectionAssert.AreEqual(new[] { GameSectionIds.Icon, GameSectionIds.Images }, page.Problems.Select(static problem => problem.SectionId).ToArray(), "In the order of the page.");
		Assert.AreEqual("title-logo", page.Problems[1].SlotId);

		_harness.Slot("title-logo").Notice!.FooterActions[0].Command.Execute(null);

		Assert.AreEqual("TombIDE.Shell.StatusBar.ProblemOne", _harness.Parts.StatusBar.PageProblemText);
	}

	[TestMethod]
	public async Task NextAndPreviousProblemStepThroughTheProblemsAndAskTheViewToShowEach()
	{
		GamePageViewModel page = await _harness.OpenAsync(EngineIds.Trng);

		Assert.IsFalse(page.NextProblemCommand.CanExecute(null), "With no problem there is nothing to go to.");

		WriteIconWithoutSmallSizes();
		await page.RefreshAsync();
		await _harness.Slot("title-logo").ChooseFileAsync(_harness.UserFile("logo.png", TestImages.Png(TestImages.Solid(1024, 512, 10, 120, 200, 255))));

		page.NextProblemCommand.Execute(null);

		Assert.AreEqual(new GameScrollRequest(GameSectionIds.Icon, null), page.ScrollRequest);

		page.NextProblemCommand.Execute(null);

		Assert.AreEqual(new GameScrollRequest(GameSectionIds.Images, "title-logo"), page.ScrollRequest);

		page.NextProblemCommand.Execute(null);

		Assert.AreEqual(GameSectionIds.Icon, page.ScrollRequest?.SectionId, "It goes round.");

		page.PreviousProblemCommand.Execute(null);

		Assert.AreEqual("title-logo", page.ScrollRequest?.SlotId);

		_harness.Parts.StatusBar.PageProblemCommand.Execute(null);

		Assert.AreEqual(GameSectionIds.Icon, page.ScrollRequest?.SectionId, "The status bar goes to the next problem as F8 does.");
	}

	[TestMethod]
	public async Task TheCommandsOfThePageRunFromAnyPageAndBringTheirSectionIntoView()
	{
		GamePageViewModel page = await _harness.OpenAsync(EngineIds.Trng);

		Assert.IsTrue(_harness.Session.NavigateTo(ShellPageIds.Levels));
		Assert.AreNotSame(page, _harness.Session.CurrentPage);

		ShellCommand command = _harness.Parts.Shell.Commands.Find(GameCommandIds.ChangeSlot("title-logo")) ?? throw new AssertFailedException("The Command Center has no entry for the logo.");

		Assert.IsTrue(command.CanRun, "The entry runs while another page is in front.");
		Assert.AreEqual(ShellCommandCategories.Game, command.Category);
		Assert.AreEqual("TombIDE.Shell.Commands.GameChangeTitleLogo", command.TitleKey);

		// The picker is canceled: the entry only has to bring the slot into view and ask.
		command.Command.Execute(null);

		Assert.AreSame(page, _harness.Session.CurrentPage, "The entry opens the page first.");
		Assert.AreEqual(new GameScrollRequest(GameSectionIds.Images, "title-logo"), page.ScrollRequest);

		_harness.Session.NavigateTo(ShellPageIds.Levels);

		_harness.Parts.Shell.Commands.Find(GameCommandIds.EditSplashBars)!.Command.Execute(null);

		Assert.AreEqual(new GameScrollRequest(GameSectionIds.Splash, FocusBars: true), page.ScrollRequest);
	}

	[TestMethod]
	public async Task OneChangeCommandIsInTheCatalogForEverySlotAnEngineHasAndOnlyTheEnginesOwnCanRun()
	{
		_ = await _harness.OpenAsync(EngineIds.Tr1x);

		IReadOnlyList<(string CommandId, string TitleKey)> slots = GameCommandIds.GetSlotCommands();

		CollectionAssert.AreEquivalent(
			new[] { "loading-screen", "title-logo", "legal-screen", "menu-image", "title-loading-screen", "intro-image" },
			slots.Select(static slot => GameCommandIds.GetSlotId(slot.CommandId)).ToArray());
		Assert.IsTrue(slots.All(slot => _harness.Parts.Shell.Commands.Find(slot.CommandId) is not null));
		Assert.IsTrue(_harness.Parts.Shell.Commands.Find(GameCommandIds.ChangeSlot("legal-screen"))!.CanRun);
		Assert.IsFalse(_harness.Parts.Shell.Commands.Find(GameCommandIds.ChangeSlot("loading-screen"))!.CanRun, "The page of this project has no loading screen.");
	}

	[TestMethod]
	public async Task NextProblemRunsOnlyWhileThePageIsShown()
	{
		GamePageViewModel page = await _harness.OpenAsync(EngineIds.Trng);

		WriteIconWithoutSmallSizes();
		await page.RefreshAsync();

		_harness.Session.NavigateTo(ShellPageIds.Levels);

		Assert.IsFalse(_harness.Parts.Shell.Commands.Find(GameCommandIds.NextProblem)!.CanRun);

		_harness.Session.NavigateTo(ShellPageIds.Game);

		Assert.IsTrue(_harness.Parts.Shell.Commands.Find(GameCommandIds.NextProblem)!.CanRun);
		CollectionAssert.AreEqual(new[] { "F8" }, ShellShortcuts.GetDefaults(GameCommandIds.NextProblem).ToArray());
		CollectionAssert.AreEqual(new[] { "Shift+F8" }, ShellShortcuts.GetDefaults(GameCommandIds.PreviousProblem).ToArray());
		Assert.AreEqual(0, ShellShortcuts.FindConflicts().Count);
	}

	[TestMethod]
	public async Task AWriteKeepsTheSessionOnThePageUntilItEnds()
	{
		GamePageViewModel page = await _harness.OpenAsync(EngineIds.Trng);

		Assert.IsTrue(_harness.Session.NavigateTo(ShellPageIds.Game));
		Assert.IsTrue(page.CanLeave);

		using (page.Busy.Begin())
		{
			Assert.IsFalse(page.CanLeave);
			Assert.IsFalse(_harness.Session.CanLeaveCurrentPage);
			Assert.IsFalse(page.Project.RenameLauncherCommand.CanExecute(null), "The commands that change the project wait.");
			Assert.IsFalse(_harness.Slot("loading-screen").UseBlankCommand.CanExecute(null));
			Assert.IsFalse(_harness.Session.NavigateTo(ShellPageIds.Levels), "The page cannot be left.");
		}

		Assert.IsTrue(page.CanLeave);
		Assert.IsTrue(_harness.Slot("loading-screen").UseBlankCommand.CanExecute(null));
	}

	[TestMethod]
	public async Task AnEngineWithNoPluginsHasNoPluginsRowAndTheScriptFolderOfAnEngineThatKeepsItIsFixed()
	{
		GamePageViewModel trng = await _harness.OpenAsync(EngineIds.Trng, "Classic");

		CollectionAssert.AreEqual(
			new[] { GameLocationKind.Project, GameLocationKind.EngineFolder, GameLocationKind.Script, GameLocationKind.Levels, GameLocationKind.Plugins },
			trng.Project.Locations.Select(static row => row.Kind).ToArray());
		Assert.IsTrue(trng.Project.Locations.Single(static row => row.Kind == GameLocationKind.Script).CanChange);

		GamePageViewModel tr1x = await _harness.OpenAsync(EngineIds.Tr1x, "Remastered");

		Assert.IsFalse(tr1x.Project.Locations.Any(static row => row.Kind == GameLocationKind.Plugins));

		LocationRowViewModel script = tr1x.Project.Locations.Single(static row => row.Kind == GameLocationKind.Script);

		Assert.IsTrue(script.IsFixed, "The engine keeps its script folder where it is.");
		Assert.IsFalse(script.CanChange);
		Assert.IsNull(script.ChangeCommand);
	}

	[TestMethod]
	public async Task AFileThatNothingExpectedStopsItsSectionAndNotTheOnesAfterIt()
	{
		_ = await _harness.OpenAsync(EngineIds.Trng);

		GameServices real = _harness.Parts.GameServices;
		var failure = new InvalidOperationException("A bug of a decoder.");

		// The icon is read first, and its read fails with something that no check of the section expects.
		var page = new GamePageViewModel(_harness.Session, real with { Icons = new FailingIconService(real.Icons, failure) });

		await page.Loaded;

		Assert.AreEqual("TombIDE.Shell.Game.Icon.Unreadable", page.Icon.Notice?.Message, "The section says that it cannot be read.");
		Assert.IsTrue(page.Icon.HasLauncher, "It is not taken for a project without a launcher.");
		Assert.IsTrue(page.Images.Find("loading-screen")!.HasPicture, "The sections after it were read.");
		Assert.IsTrue(page.Splash.CanEditSettings);
	}

	[TestMethod]
	public async Task ASlotThatCannotBeReadSaysSoAndCountsAsAProblemAndTheOthersAreRead()
	{
		_ = await _harness.OpenAsync(EngineIds.Trng);

		GameServices real = _harness.Parts.GameServices;
		var page = new GamePageViewModel(_harness.Session, real with { Images = new FailingImageStore(real.Images, new NotSupportedException("A picture of a kind that nobody thought of.")) });

		await page.Loaded;

		ImageSlotViewModel loading = page.Images.Find("loading-screen")!;

		Assert.AreEqual("TombIDE.Shell.Game.Status.Unreadable", loading.StatusText);
		Assert.AreEqual(NoticeSeverity.Error, loading.StatusSeverity);
		Assert.IsFalse(loading.HasPicture);
		Assert.IsTrue(page.ProblemCount > 0, "A picture that cannot be read is a problem of the page.");
		Assert.IsNull(page.Icon.Notice, "The icon was read.");
	}

	[TestMethod]
	public async Task AFileOfSplashXmlThatNothingExpectedIsToldAsUnreadable()
	{
		_ = await _harness.OpenAsync(EngineIds.Trng);

		GameServices real = _harness.Parts.GameServices;
		var page = new GamePageViewModel(_harness.Session, real with { Splash = new FailingSplashStore(real.Splash, new InvalidCastException("Not expected.")) });

		await page.Loaded;

		Assert.AreEqual("TombIDE.Shell.Game.Splash.FileUnreadable", page.Splash.Notice?.Message);
		Assert.IsFalse(page.Splash.CanEditSettings);
		Assert.IsTrue(page.Images.Find("loading-screen")!.HasPicture, "The slots after it were read.");
	}

	// An icon with a 256 pixel image and a 48 pixel image: Windows reads 32 and 16 pixels too. The service never writes an icon that lacks a size, so the test writes one with the writer of the Toolkit.
	private void WriteIconWithoutSmallSizes()
	{
		string launcher = _harness.Project.FindProjectLauncher() ?? throw new AssertFailedException("No launcher.");
		RasterImage large = TestImages.Gradient(256, 256, blue: 40);
		RasterImage medium = TestImages.Gradient(48, 48, blue: 41);

		File.WriteAllBytes(launcher, ExecutableIconWriter.Replace(File.ReadAllBytes(launcher), new IconImageSet([IconImage.FromPng(large), IconImage.FromBitmap(medium)])));
	}
}
