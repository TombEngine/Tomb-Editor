using TombIDE.Presentation.Game;
using TombIDE.Presentation.LevelManager;
using TombIDE.Presentation.PluginManager;
using TombIDE.Presentation.Shell;
using TombIDE.Presentation.Shell.Headings;
using TombIDE.Presentation.Shell.Loading;
using TombIDE.Presentation.Shell.Pages;
using EngineIds = TombIDE.Fixtures.EngineIds;

namespace TombIDE.Core.Tests.Shell;

/// <summary>
/// The status bar, the mode pages and the heading of a sub-page (plan step 4.3, design V07, V09 and R8 to R10).
/// </summary>
[TestClass]
public class StatusBarAndPagesTests
{
	private ShellParts _parts = null!;

	[TestInitialize]
	public void Create()
	{
		_parts = new ShellParts(static self => self.StandardPages());
	}

	[TestCleanup]
	public void Delete()
		=> _parts.Dispose();

	private StatusBarViewModel Bar => _parts.StatusBar;

	[TestMethod]
	public void TheStatusBarSaysReadyAndShowsNoEngineOnTheStartPage()
	{
		Assert.AreEqual("TombIDE.Shell.StatusBar.Ready", Bar.Message);
		Assert.IsFalse(Bar.HasEngine);
		Assert.IsFalse(Bar.HasProjectCount);
	}

	[TestMethod]
	public async Task TheEngineItemNamesTheEngineAndItsInstalledVersion()
	{
		await _parts.OpenAsync("Verdant Temple", EngineIds.Ten);

		Assert.IsTrue(Bar.HasEngine);
		Assert.AreEqual("Tomb Engine 1.7.2.0", Bar.EngineText, "The fixture executable carries the version 1.7.2.0.");
		Assert.AreEqual("TombIDE.Shell.EngineUpdate.Item.Tooltip", Bar.EngineTooltip);

		await _parts.OpenAsync("Lantern Keep", EngineIds.Trle);

		Assert.AreEqual("TRLE", Bar.EngineText, "An engine without a version number is named alone.");
	}

	[TestMethod]
	public async Task TheEngineItemFollowsTheProjectInFrontAndTheCountSaysHowManyAreOpen()
	{
		ProjectSessionViewModel first = await _parts.OpenAsync("Verdant Temple", EngineIds.Ten);

		Assert.IsFalse(Bar.HasProjectCount, "One project needs no count.");

		await _parts.OpenAsync("Copper Mines", EngineIds.Tr2x);

		Assert.IsTrue(Bar.HasProjectCount);
		Assert.AreEqual("TombIDE.Shell.StatusBar.ProjectsOpen(2)", Bar.ProjectCountText);
		StringAssert.StartsWith(Bar.EngineText, "TR2X");

		_parts.Shell.SwitchTo(first);

		StringAssert.StartsWith(Bar.EngineText, "Tomb Engine");

		_parts.Shell.ShowStartPage();

		Assert.IsFalse(Bar.HasEngine);
	}

	[TestMethod]
	public void TheMessageIsWhatWasReportedLast()
	{
		Bar.Report("Started Verdant Temple");

		Assert.AreEqual("Started Verdant Temple", Bar.Message);
	}

	[TestMethod]
	public void TheMessageOfAFailureExpiresByItselfThroughTheDispatcherAndALaterMessageStays()
	{
		var time = new ManualTimer();
		var dispatcher = new QueuedDispatcher();
		var bar = new StatusBarViewModel(_parts.Text, _parts.EngineStatus, dispatcher, time);

		bar.ReportFailure("Creating Verdant Temple failed.");

		Assert.AreEqual("Creating Verdant Temple failed.", bar.Message);
		Assert.AreEqual(TimeSpan.FromSeconds(10.0), time.DueTime, "The failure stays for a few seconds.");

		time.Fire(0);

		Assert.AreEqual(1, dispatcher.PostedCount, "The timer ends on a pool thread: the end is posted to the UI thread.");
		Assert.AreEqual("Creating Verdant Temple failed.", bar.Message, "Nothing changed before the UI thread ran it.");

		dispatcher.RunPosted();

		Assert.AreEqual("TombIDE.Shell.StatusBar.Ready", bar.Message, "The failure is gone and the bar says Ready.");

		bar.ReportFailure("Creating Copper Mines failed.");
		bar.Report("Started Verdant Temple");
		time.Fire(1);
		dispatcher.RunPosted();

		Assert.AreEqual("Started Verdant Temple", bar.Message, "A message that came after the failure is not removed by its timer.");
	}

	[TestMethod]
	public async Task TheMessageOfAFailureEndsWhenAnotherProjectComesToTheFront()
	{
		var dispatcher = new QueuedDispatcher();

		using var parts = new ShellParts(static self => self.StandardPages(), statusDispatcher: dispatcher, statusTime: new ManualTimer());

		ProjectSessionViewModel first = await parts.OpenAsync("Verdant Temple", EngineIds.Ten);
		_ = await parts.OpenAsync("Copper Mines", EngineIds.Tr2x);

		parts.StatusBar.ReportFailure("Creating Salt Cellar failed.");
		dispatcher.RunPosted();

		Assert.AreEqual("Creating Salt Cellar failed.", parts.StatusBar.Message, "A failure stays while the user looks at the same project.");

		parts.Shell.SwitchTo(first);

		Assert.AreEqual(1, dispatcher.PostedCount, "The change of project posts the end of the message.");

		dispatcher.RunPosted();

		Assert.AreEqual("TombIDE.Shell.StatusBar.Ready", parts.StatusBar.Message);

		// A message that came after the failure is not ended by the change of project that follows.
		parts.StatusBar.ReportFailure("Creating Moss Garden failed.");
		parts.StatusBar.Report("Started Verdant Temple");
		parts.Shell.SwitchTo(first);
		dispatcher.RunPosted();

		Assert.AreEqual("Started Verdant Temple", parts.StatusBar.Message);
	}

	[TestMethod]
	public async Task TheActionOfAProjectShowsWhileThatProjectIsInFrontAndIsGoneWhenItCloses()
	{
		ProjectSessionViewModel first = await _parts.OpenAsync("Verdant Temple", EngineIds.Ten);
		ProjectSessionViewModel second = await _parts.OpenAsync("Copper Mines", EngineIds.Tr2x);
		int runs = 0;

		Bar.Report(first, "Changed a picture", "Undo", () => runs++);

		Assert.AreEqual("Changed a picture", Bar.Message);
		Assert.IsFalse(Bar.HasAction, "The other project is in front: its Undo is not offered.");

		Bar.ActionCommand.Execute(null);

		Assert.AreEqual(0, runs, "A hidden action does not run.");

		_parts.Shell.SwitchTo(first);

		Assert.IsTrue(Bar.HasAction, "The offer is back with its project.");

		_parts.Shell.SwitchTo(second);

		Assert.IsFalse(Bar.HasAction);

		_parts.Shell.SwitchTo(first);

		Assert.IsTrue(await _parts.Shell.CloseSessionAsync(first));

		Assert.IsFalse(Bar.HasAction, "The project closed, and its offer with it.");

		_parts.Shell.SwitchTo(second);

		Assert.IsFalse(Bar.HasAction);
		Assert.AreEqual(0, runs);
	}

	[TestMethod]
	public async Task TheActionOfNoProjectIsOfferedWhicheverProjectIsInFrontAndRunsOnce()
	{
		_ = await _parts.OpenAsync("Verdant Temple", EngineIds.Ten);

		int runs = 0;

		Bar.Report("Removed Verdant Temple from the list", "Undo", () => runs++);

		Assert.IsTrue(Bar.HasAction);

		Bar.ActionCommand.Execute(null);
		Bar.ActionCommand.Execute(null);

		Assert.AreEqual(1, runs);
		Assert.IsFalse(Bar.HasAction);
	}

	[TestMethod]
	public async Task TheProblemsOfAProjectThatClosedAreForgotten()
	{
		ProjectSessionViewModel first = await _parts.OpenAsync("Verdant Temple", EngineIds.Ten);
		ProjectSessionViewModel second = await _parts.OpenAsync("Copper Mines", EngineIds.Tr2x);

		Bar.ReportPageProblems(first, 2, goToNext: null);
		Bar.ReportPageProblems(second, 1, goToNext: null);

		Assert.AreEqual(2, Bar.PageProblemOwnerCount);
		Assert.AreEqual("TombIDE.Shell.StatusBar.ProblemOne", Bar.PageProblemText, "The project in front is the second one.");

		Assert.IsTrue(await _parts.Shell.CloseSessionAsync(first));

		Assert.AreEqual(1, Bar.PageProblemOwnerCount, "The project that closed left nothing behind.");
		Assert.AreEqual("TombIDE.Shell.StatusBar.ProblemOne", Bar.PageProblemText, "The project in front keeps its count.");
	}

	[TestMethod]
	public async Task TheEngineItemOpensUpdateEngineForAnEngineThatHasOne()
	{
		ProjectSessionViewModel session = await _parts.OpenAsync("Verdant Temple", EngineIds.Ten);

		Assert.IsTrue(Bar.EngineCommand.CanExecute(null));

		Bar.EngineCommand.Execute(null);

		Assert.AreEqual(ShellPageIds.UpdateEngine, session.Navigation.Current?.PageId);

		ProjectSessionViewModel classic = await _parts.OpenAsync("Classic Game", EngineIds.Trle);

		Assert.IsTrue(classic.IsActive);
		Assert.IsFalse(Bar.EngineCommand.CanExecute(null), "TRLE has no update: its item opens nothing.");
	}

	[TestMethod]
	public async Task ANewProjectStartsOnTheLevelManagerWithItsHeading()
	{
		ProjectSessionViewModel session = await _parts.OpenAsync("Verdant Temple", EngineIds.Ten);

		var page = (LevelManagerPageViewModel?)session.CurrentPage;

		Assert.IsNotNull(page);
		Assert.AreEqual("TombIDE.Shell.Modes.Levels.Title", page.Title);
		Assert.AreEqual("Misc/ide-levels", page.IconKey);
		Assert.AreEqual("TombIDE.Shell.Modes.Levels.Context(3)", page.Context, "The fixture project lists three levels.");

		await page.Loaded;

		Assert.AreEqual("TombIDE.Shell.Modes.Levels.Context(3)", page.Context, "The list read from the disk has the same three.");
	}

	[TestMethod]
	public async Task EveryModePageOfAConvertedProjectCarriesTheNoticeOfItsSession()
	{
		ProjectSessionViewModel session = await _parts.OpenAsync("Sunken Archive", EngineIds.Trng);

		Assert.IsNotNull(session.Notice, "The fixture is a project of the old format.");

		foreach (string pageId in session.GetModePageIds())
		{
			session.NavigateTo(pageId);

			ConversionNoticeViewModel? shown = session.CurrentPage switch
			{
				ModePageViewModel mode => mode.Notice,
				LevelManagerPageViewModel levels => levels.Notice,
				PluginManagerPageViewModel plugins => plugins.Notice,
				ScriptPageViewModel script => script.Notice,
				_ => null
			};

			Assert.AreSame(session.Notice, shown, pageId);
		}
	}

	[TestMethod]
	public async Task OnlyTheScriptModeHasNoHeadingBecauseTheStudioFillsTheArea()
	{
		ProjectSessionViewModel session = await _parts.OpenAsync("Verdant Temple", EngineIds.Ten);

		foreach (string pageId in session.GetModePageIds())
		{
			session.NavigateTo(pageId);

			// The Script mode is the studio itself (a page of its own, with no heading at all); every other mode has its heading.
			if (pageId == ShellPageIds.Script)
			{
				Assert.IsInstanceOfType(session.CurrentPage, typeof(ScriptPageViewModel));

				continue;
			}

			if (pageId == ShellPageIds.Levels)
			{
				Assert.IsInstanceOfType(session.CurrentPage, typeof(LevelManagerPageViewModel), "The Level Manager has its heading in its own view.");

				continue;
			}

			if (pageId == ShellPageIds.Game)
			{
				Assert.IsInstanceOfType(session.CurrentPage, typeof(GamePageViewModel), "The Game page has its heading in its own view.");

				continue;
			}

			var page = (ModePageViewModel?)session.CurrentPage;

			Assert.IsNotNull(page);
			Assert.IsTrue(page.HasHeading, pageId);
		}
	}

	[TestMethod]
	public async Task TheScriptModeOfASessionWithoutAStudioIsThePlaceholderWithNoHeading()
	{
		_parts.Studios.NoStudio = true;

		ProjectSessionViewModel session = await _parts.OpenAsync("Verdant Temple", EngineIds.Ten);

		session.NavigateTo(ShellPageIds.Script);

		var page = (ModePageViewModel?)session.CurrentPage;

		Assert.IsNotNull(page);
		Assert.IsFalse(page.HasHeading);
	}

	[TestMethod]
	public async Task OnlyAnEngineWithPluginsOffersThePluginManager()
	{
		ProjectSessionViewModel trng = await _parts.OpenAsync("Sunken Archive", EngineIds.Trng);
		ProjectSessionViewModel ten = await _parts.OpenAsync("Verdant Temple", EngineIds.Ten);

		CollectionAssert.AreEqual(new[] { "levels", "script", "plugins", "game" }, trng.GetModePageIds().ToArray());
		CollectionAssert.AreEqual(new[] { "levels", "script", "game" }, ten.GetModePageIds().ToArray());
	}

	[TestMethod]
	public async Task TheHeadingOfASubPageHasTheBreadcrumbAndABackThatTheHistoryDrives()
	{
		ProjectSessionViewModel session = await _parts.OpenAsync("Verdant Temple", EngineIds.Ten);
		var heading = new SubPageHeadingViewModel(session, _parts.Text, _parts.Shortcuts, ["Level Manager", "New Level"])
		{
			Detail = "Step 1 of 2"
		};

		Assert.AreEqual("New Level", heading.Title);
		CollectionAssert.AreEqual(new[] { "Level Manager" }, heading.Parents.ToArray());
		Assert.IsTrue(heading.HasDetail);
		StringAssert.Contains(heading.BackTooltip, "Alt+Left");
		Assert.IsFalse(heading.BackCommand.CanExecute(null), "There is nothing before the first page.");

		_ = session.NavigateTo(ShellPageIds.Script);

		Assert.IsTrue(heading.BackCommand.CanExecute(null));

		heading.IsBusy = true;

		Assert.IsFalse(heading.BackCommand.CanExecute(null), "Back is disabled while an operation of the page runs.");

		heading.IsBusy = false;
		heading.BackCommand.Execute(null);

		Assert.AreEqual(ShellPageIds.Levels, session.Navigation.Current?.PageId);
	}
}
