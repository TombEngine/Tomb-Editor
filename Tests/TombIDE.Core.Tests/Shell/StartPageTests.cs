using CommunityToolkit.Mvvm.Input;
using System.Text.Json;
using System.Windows.Input;
using TombIDE.Core.Recents;
using TombIDE.Fixtures;
using TombIDE.Presentation.Shell;
using TombIDE.Presentation.StartPage;
using EngineIds = TombIDE.Fixtures.EngineIds;

namespace TombIDE.Core.Tests.Shell;

/// <summary>
/// The start page: the groups by the time of the last opening, the search, the open projects, the
/// missing projects, the inline actions, the tiles and the first-run state.
/// </summary>
[TestClass]
public class StartPageTests
{
	private ShellParts _parts = null!;

	private StartPageViewModel Page => _parts.StartPage;

	[TestInitialize]
	public void CreateShell()
		=> _parts = new ShellParts();

	[TestCleanup]
	public void DeleteShell()
		=> _parts.Dispose();

	// A project on the list that is not open, with the time that it was last opened.
	private async Task<string> AddRecentAsync(string name, DateTime? openedUtc, string engineId = EngineIds.Trle, FixtureOptions? options = null)
	{
		string file = _parts.Workspace.CreateProject(engineId, options, name).TrprojPath;

		_ = await _parts.Recents.AddAsync(file);

		if (openedUtc is { } opened)
			SetTime(file, opened);

		return file;
	}

	private void SetTime(string file, DateTime openedUtc)
	{
		string timesFile = Path.Combine(_parts.Workspace.Root, "config", RecentProjectsStore.TimesFileName);
		Dictionary<string, string> times = File.Exists(timesFile) ? JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(timesFile)) ?? [] : [];

		times[file] = openedUtc.ToString("O");
		File.WriteAllText(timesFile, JsonSerializer.Serialize(times));
	}

	private string[] Shown()
		=> [.. Page.Items.Select(static item => item is StartPageGroupHeading heading ? "# " + heading.Title : ((StartPageProjectRow)item).Name)];

	[TestMethod]
	[DataRow(0, StartPageGroup.Today)]
	[DataRow(-12, StartPageGroup.Today)]
	[DataRow(-13, StartPageGroup.Yesterday)]
	[DataRow(-36, StartPageGroup.Yesterday)]
	[DataRow(-37, StartPageGroup.ThisWeek)]
	[DataRow(-24 * 6 - 12, StartPageGroup.ThisWeek)]
	[DataRow(-24 * 6 - 13, StartPageGroup.Older)]
	[DataRow(-24 * 30, StartPageGroup.Older)]
	[DataRow(5, StartPageGroup.Today)]
	public void TheGroupIsTheCalendarDayOfTheLastOpening(int hoursFromNoon, StartPageGroup expected)
	{
		var now = new DateTimeOffset(2026, 11, 27, 12, 0, 0, TimeSpan.Zero);

		Assert.AreEqual(expected, StartPageGrouping.GroupOf(now.UtcDateTime.AddHours(hoursFromNoon), now, TimeZoneInfo.Utc));
	}

	[TestMethod]
	public void AProjectWithNoTimeIsOlder()
		=> Assert.AreEqual(StartPageGroup.Older, StartPageGrouping.GroupOf(null, DateTimeOffset.UtcNow, TimeZoneInfo.Utc));

	[TestMethod]
	public void TheDaysAreThoseOfTheTimeZoneOfTheUser()
	{
		// 23:30 UTC on the 26th is 00:30 on the 27th in a zone one hour ahead: today there, yesterday in UTC.
		var now = new DateTimeOffset(2026, 11, 27, 12, 0, 0, TimeSpan.Zero);
		TimeZoneInfo ahead = TimeZoneInfo.CreateCustomTimeZone("ahead", TimeSpan.FromHours(1), "ahead", "ahead");
		DateTime opened = new(2026, 11, 26, 23, 30, 0, DateTimeKind.Utc);

		Assert.AreEqual(StartPageGroup.Yesterday, StartPageGrouping.GroupOf(opened, now, TimeZoneInfo.Utc));
		Assert.AreEqual(StartPageGroup.Today, StartPageGrouping.GroupOf(opened, now, ahead));
	}

	[TestMethod]
	public async Task TheRecentProjectsAreGroupedByTheDayOfTheLastOpeningNewestFirst()
	{
		_ = await AddRecentAsync("Older Project", new DateTime(2026, 10, 1, 9, 0, 0, DateTimeKind.Utc));
		_ = await AddRecentAsync("Today Early", new DateTime(2026, 11, 27, 8, 0, 0, DateTimeKind.Utc));
		_ = await AddRecentAsync("Yesterday One", new DateTime(2026, 11, 26, 20, 0, 0, DateTimeKind.Utc));
		_ = await AddRecentAsync("Today Late", new DateTime(2026, 11, 27, 11, 0, 0, DateTimeKind.Utc));
		_ = await AddRecentAsync("This Week One", new DateTime(2026, 11, 23, 20, 0, 0, DateTimeKind.Utc));
		_ = await AddRecentAsync("Never Opened", null);

		await Page.RefreshAsync();

		CollectionAssert.AreEqual(
			new[]
			{
				"# TombIDE.Shell.StartPage.Group.Today", "Today Late", "Today Early",
				"# TombIDE.Shell.StartPage.Group.Yesterday", "Yesterday One",
				"# TombIDE.Shell.StartPage.Group.ThisWeek", "This Week One",
				"# TombIDE.Shell.StartPage.Group.Older", "Older Project", "Never Opened"
			},
			Shown());
	}

	[TestMethod]
	public async Task OnlyTheGroupsThatHaveProjectsHaveAHeading()
	{
		_ = await AddRecentAsync("Only One", new DateTime(2026, 11, 26, 20, 0, 0, DateTimeKind.Utc));

		await Page.RefreshAsync();

		CollectionAssert.AreEqual(new[] { "# TombIDE.Shell.StartPage.Group.Yesterday", "Only One" }, Shown());
		Assert.IsFalse(Page.Items[0].IsSelectable, "A heading cannot be chosen.");
	}

	[TestMethod]
	public async Task TheHeadingNamesTheNumberOfProjects()
	{
		await Page.RefreshAsync();

		Assert.AreEqual(string.Empty, Page.HeadingContext, "No project, no count.");

		_ = await AddRecentAsync("One", DateTime.UtcNow);
		await Page.RefreshAsync();

		Assert.AreEqual("TombIDE.Shell.StartPage.OneProject", Page.HeadingContext);

		_ = await AddRecentAsync("Two", DateTime.UtcNow);
		_ = await AddRecentAsync("Three", DateTime.UtcNow);
		await Page.RefreshAsync();

		Assert.AreEqual("TombIDE.Shell.StartPage.ProjectCount(3)", Page.HeadingContext);
	}

	[TestMethod]
	public async Task TheSearchNarrowsTheListByNameOrPathAndIsRemovedByClearing()
	{
		_ = await AddRecentAsync("Verdant Temple", new DateTime(2026, 11, 27, 8, 0, 0, DateTimeKind.Utc));
		_ = await AddRecentAsync("Sunken Archive", new DateTime(2026, 11, 26, 8, 0, 0, DateTimeKind.Utc));
		_ = await AddRecentAsync("Copper Mines", new DateTime(2026, 11, 20, 8, 0, 0, DateTimeKind.Utc));

		await Page.RefreshAsync();

		Page.SearchText = "verdant";
		await Page.RefreshAsync();

		CollectionAssert.AreEqual(new[] { "# TombIDE.Shell.StartPage.Group.Today", "Verdant Temple" }, Shown());

		// The folder counts too: every project folder is below the workspace, and each is named like the project.
		Page.SearchText = "MINES";
		await Page.RefreshAsync();

		CollectionAssert.AreEqual(new[] { "# TombIDE.Shell.StartPage.Group.Older", "Copper Mines" }, Shown());

		Page.SearchText = "no such project";
		await Page.RefreshAsync();

		Assert.AreEqual(0, Page.Items.Count);
		Assert.IsTrue(Page.HasNoMatches);
		Assert.IsTrue(Page.HasProjects, "The projects are there; the search matches none.");
		Assert.IsFalse(Page.IsFirstRun);

		Page.ClearSearchCommand.Execute(null);
		await Page.RefreshAsync();

		Assert.AreEqual(6, Page.Items.Count);
		Assert.IsFalse(Page.HasNoMatches);
	}

	[TestMethod]
	public async Task TheFirstRunPageIsShownUntilAProjectIsKnown()
	{
		await Page.RefreshAsync();

		Assert.IsTrue(Page.IsFirstRun);
		Assert.IsFalse(Page.HasProjects);
		Assert.AreEqual(3, Page.Tiles.Count);

		_ = await AddRecentAsync("First Project", null);
		await Page.RefreshAsync();

		Assert.IsFalse(Page.IsFirstRun);
		Assert.IsTrue(Page.HasProjects);
	}

	[TestMethod]
	public async Task TheThreeTilesCreateOpenAndImport()
	{
		await Page.RefreshAsync();

		CollectionAssert.AreEqual(
			new[] { "TombIDE.Shell.StartPage.Tile.New.Title", "TombIDE.Shell.StartPage.Tile.Open.Title", "TombIDE.Shell.StartPage.Tile.Import.Title" },
			Page.Tiles.Select(static tile => tile.Title).ToArray());
		CollectionAssert.AreEqual(new[] { "General/plus_math", "General/folder", "General/Import" }, Page.Tiles.Select(static tile => tile.IconKey).ToArray());

		Page.Tiles[0].Command.Execute(null);

		Assert.AreEqual(StartPageKind.NewProject, _parts.Shell.StartPage.Kind);

		// Import Project Using a .exe File: the dialog answers with the program of a game.
		_parts.Dialogs.PickedFile = Path.Combine(Path.GetDirectoryName(_parts.CreateProject("Imported Game"))!, "PLAY.exe");

		await RunAsync(Page.Tiles[2].Command);

		Assert.AreEqual(StartPageKind.ImportProject, _parts.Shell.StartPage.Kind);

		// Open a .trproj File: the picker answers with a project.
		string file = _parts.CreateProject("Picked Project");

		_parts.Dialogs.PickedFile = file;

		await RunAsync(Page.Tiles[1].Command);

		Assert.AreEqual("Picked Project", _parts.Shell.ActiveSession?.Name);
	}

	[TestMethod]
	public async Task OpeningARowOpensTheProjectAndLeavesTheStartPage()
	{
		_ = await AddRecentAsync("Sunken Archive", new DateTime(2026, 11, 27, 8, 0, 0, DateTimeKind.Utc));

		await Page.RefreshAsync();

		StartPageProjectRow row = Page.SelectedProject ?? throw new AssertFailedException("The first project is selected.");

		await RunAsync(row.OpenCommand);

		Assert.AreEqual("Sunken Archive", _parts.Shell.ActiveSession?.Name);
		Assert.IsFalse(_parts.Shell.IsStartPageShown);
	}

	[TestMethod]
	public async Task AnOpenProjectIsListedOnceAmongTheOpenProjectsWithItsStateAndNeverAmongTheRecentOnes()
	{
		_ = await AddRecentAsync("Copper Mines", new DateTime(2026, 11, 27, 8, 0, 0, DateTimeKind.Utc));

		ProjectSessionViewModel open = await _parts.OpenAsync("Sunken Archive");

		_parts.Studios.Studios["Sunken Archive"].HasUnsavedWork = true;

		_parts.Shell.ShowStartPage();
		await Page.RefreshAsync();

		CollectionAssert.AreEqual(
			new[] { "# TombIDE.Shell.StartPage.Group.Open", "Sunken Archive", "# TombIDE.Shell.StartPage.Group.Today", "Copper Mines" },
			Shown());

		var row = (StartPageProjectRow)Page.Items[1];

		Assert.IsTrue(row.IsOpen);
		Assert.IsFalse(row.IsActive, "The start page is in front: no project is.");
		Assert.IsTrue(row.HasUnsavedWork);
		StringAssert.StartsWith(row.Detail, "TombIDE.Shell.StartPage.UnsavedWork - ");
		Assert.AreEqual("TombIDE.Shell.StartPage.OpenAndTotal(1|TombIDE.Shell.StartPage.ProjectCount(2))", Page.HeadingContext);

		Page.SelectedProject = row;

		Assert.AreEqual("TombIDE.Shell.StartPage.SwitchSelected", Page.PrimaryActionText);

		await RunAsync(Page.OpenSelectedCommand);

		Assert.AreSame(open, _parts.Shell.ActiveSession, "Choosing an open project switches to it.");
		Assert.AreEqual(1, _parts.Shell.Sessions.Count, "It was not opened a second time.");
	}

	[TestMethod]
	public async Task TheProjectInFrontHasTheActiveMark()
	{
		ProjectSessionViewModel open = await _parts.OpenAsync("Sunken Archive");

		await Page.RefreshAsync();

		var row = Page.Items.OfType<StartPageProjectRow>().Single();

		Assert.IsTrue(row.IsActive);
		Assert.AreEqual("TombIDE.Shell.StartPage.Active", row.ActiveText);
		Assert.AreEqual(open.EngineBadge, row.EngineBadge);
		Assert.AreEqual("TombIDE.Shell.StartPage.Menu.Switch", row.OpenMenuText);
	}

	[TestMethod]
	public async Task AMissingProjectStaysOnTheListMarkedWithBrowseOpenFolderAndRemove()
	{
		string file = await AddRecentAsync("Lantern Keep", new DateTime(2026, 10, 2, 8, 0, 0, DateTimeKind.Utc));
		string folder = Path.GetDirectoryName(file)!;

		Directory.Delete(folder, recursive: true);

		await Page.RefreshAsync();

		var row = Page.Items.OfType<StartPageProjectRow>().Single();

		Assert.IsTrue(row.IsMissing);
		Assert.AreEqual("TombIDE.Shell.StartPage.Missing", row.ChipText);
		Assert.AreEqual("TombIDE.Shell.StartPage.MissingDetail(" + folder + ")", row.Detail);
		Assert.IsNull(row.LauncherPath, "There is no icon to show.");
		Assert.IsFalse(row.HasRenameButton, "A project that is not there cannot be renamed.");
		Assert.AreEqual("TombIDE.Shell.StartPage.Menu.Browse", row.OpenMenuText);
		Assert.AreEqual("TombIDE.Shell.StartPage.OpenFolderMissingTooltip", row.OpenFolderTooltip);
		Assert.IsTrue(File.Exists(Path.Combine(_parts.Workspace.Root, "config", RecentProjectsStore.FileName)), "The entry was not dropped from the list.");
		Assert.AreEqual(1, (await _parts.Recents.LoadAsync()).Count);

		// Open Folder shows the nearest folder that exists.
		row.OpenFolderCommand.Execute(null);

		CollectionAssert.AreEqual(new[] { Path.GetDirectoryName(folder)! }, _parts.Starter.Folders);
	}

	[TestMethod]
	public async Task BrowseFindsAMovedProjectAndTheListFollowsIt()
	{
		string file = await AddRecentAsync("Lantern Keep", new DateTime(2026, 10, 2, 8, 0, 0, DateTimeKind.Utc));
		string folder = Path.GetDirectoryName(file)!;
		string moved = _parts.Workspace.PathOf("Moved Away");

		// The page reads the project in the background since it is on the list, and Windows does not move a folder with an open file.
		await Page.SettledAsync();

		Directory.Move(folder, moved);

		await Page.RefreshAsync();

		_parts.Dialogs.PickedFolder = moved;

		var row = Page.Items.OfType<StartPageProjectRow>().Single();

		Assert.IsTrue(row.IsMissing);

		await RunAsync(row.BrowseCommand);

		Assert.AreEqual("Lantern Keep", _parts.Shell.ActiveSession?.Name);

		await Page.RefreshAsync();

		RecentProject entry = (await _parts.Recents.LoadAsync()).Single();

		StringAssert.StartsWith(entry.ProjectFile, moved, "The entry points at the new place.");
	}

	[TestMethod]
	public async Task RemoveFromListAsksNothingAndTheStatusBarOffersUndoThatPutsTheEntryBackAtItsPlace()
	{
		string first = await AddRecentAsync("First", new DateTime(2026, 11, 27, 8, 0, 0, DateTimeKind.Utc));
		string second = await AddRecentAsync("Second", new DateTime(2026, 11, 27, 9, 0, 0, DateTimeKind.Utc));
		string third = await AddRecentAsync("Third", new DateTime(2026, 11, 27, 10, 0, 0, DateTimeKind.Utc));

		await Page.RefreshAsync();

		var row = Page.Items.OfType<StartPageProjectRow>().Single(candidate => candidate.Name == "Second");

		await RunAsync(row.RemoveCommand);

		CollectionAssert.AreEqual(new[] { first, third }, (await _parts.Recents.LoadAsync()).Select(static entry => entry.ProjectFile).ToArray());
		Assert.AreEqual("TombIDE.Shell.StartPage.Removed(Second)", _parts.StatusBar.Message);
		Assert.IsTrue(_parts.StatusBar.HasAction);
		Assert.AreEqual("TombIDE.Shell.StartPage.Undo", _parts.StatusBar.ActionText);
		Assert.IsTrue(File.Exists(second), "The files of the project are not touched.");

		_parts.StatusBar.ActionCommand.Execute(null);

		RecentProject[] after = [.. await WaitForListAsync(3)];

		CollectionAssert.AreEqual(new[] { first, second, third }, after.Select(static entry => entry.ProjectFile).ToArray(), "Undo puts it back where it was.");
		Assert.IsNotNull(after[1].LastOpenedUtc, "With the time of its last opening.");
		Assert.IsFalse(_parts.StatusBar.HasAction, "Undo can be used once.");
	}

	[TestMethod]
	public async Task TheRowOfAnOpenProjectOffersCloseProjectAndTheOtherRowsRemoveFromList()
	{
		_ = await AddRecentAsync("Copper Mines", new DateTime(2026, 11, 27, 8, 0, 0, DateTimeKind.Utc));
		_ = await _parts.OpenAsync("Sunken Archive");

		await Page.RefreshAsync();

		StartPageProjectRow open = Page.Items.OfType<StartPageProjectRow>().Single(static row => row.IsOpen);
		StartPageProjectRow recent = Page.Items.OfType<StartPageProjectRow>().Single(static row => !row.IsOpen);

		Assert.AreEqual("TombIDE.Shell.StartPage.Menu.Close", open.RemoveMenuText);
		Assert.AreEqual("TombIDE.Shell.StartPage.CloseTooltip", open.RemoveTooltip);
		Assert.AreEqual(StartPageProjectRow.CloseProjectIconKey, open.RemoveIconKey);
		Assert.AreEqual("TombIDE.Shell.StartPage.Menu.Remove", recent.RemoveMenuText);
		Assert.AreEqual("TombIDE.Shell.StartPage.RemoveTooltip", recent.RemoveTooltip);
		Assert.AreEqual(StartPageProjectRow.RemoveFromListIconKey, recent.RemoveIconKey);
	}

	[TestMethod]
	public async Task TheRemoveButtonOfAnOpenProjectClosesItAndKeepsItOnTheRecentList()
	{
		string file = _parts.CreateProject("Sunken Archive");

		_ = await _parts.Shell.OpenProjectAsync(file);

		await Page.RefreshAsync();

		StartPageProjectRow row = Page.Items.OfType<StartPageProjectRow>().Single();

		Assert.IsTrue(row.IsOpen);

		await RunAsync(row.RemoveCommand);
		await Page.RefreshAsync();

		Assert.AreEqual(0, _parts.Shell.Sessions.Count, "The project is closed.");
		Assert.IsFalse(_parts.StatusBar.HasAction, "Nothing was removed from the list, so there is nothing to undo.");

		IReadOnlyList<RecentProject> recents = await _parts.Recents.LoadAsync();

		Assert.AreEqual(1, recents.Count, "The project stays on the recent list.");
		Assert.AreEqual(Path.GetFullPath(row.ProjectFile), Path.GetFullPath(recents[0].ProjectFile), ignoreCase: true);

		StartPageProjectRow closed = Page.Items.OfType<StartPageProjectRow>().Single();

		Assert.IsFalse(closed.IsOpen, "The row is now an ordinary recent project.");
		Assert.AreEqual("TombIDE.Shell.StartPage.Menu.Remove", closed.RemoveMenuText);
	}

	[TestMethod]
	public async Task TheDeleteKeyClosesTheSelectedOpenProjectAndRemovesTheSelectedRecentOne()
	{
		string recentFile = await AddRecentAsync("Copper Mines", new DateTime(2026, 11, 27, 8, 0, 0, DateTimeKind.Utc));
		string openFile = _parts.CreateProject("Sunken Archive");

		_ = await _parts.Shell.OpenProjectAsync(openFile);

		await Page.RefreshAsync();

		Page.SelectedProject = Page.Items.OfType<StartPageProjectRow>().Single(static row => row.IsOpen);

		await RunAsync(Page.RemoveSelectedCommand);

		Assert.AreEqual(0, _parts.Shell.Sessions.Count, "Delete closes the open project.");

		await Page.RefreshAsync();

		Page.SelectedProject = Page.Items.OfType<StartPageProjectRow>().Single(row => row.ProjectFile == recentFile);

		await RunAsync(Page.RemoveSelectedCommand);

		Assert.IsFalse((await _parts.Recents.LoadAsync()).Any(entry => entry.ProjectFile == recentFile), "Delete removes a closed project from the list.");
	}

	private async Task<IReadOnlyList<RecentProject>> WaitForListAsync(int count)
	{
		for (int attempt = 0; attempt < 100; attempt++)
		{
			IReadOnlyList<RecentProject> list = await _parts.Recents.LoadAsync();

			if (list.Count == count)
				return list;

			await Task.Delay(20);
		}

		return await _parts.Recents.LoadAsync();
	}

	[TestMethod]
	public async Task ARowOfTheLegacyProjectStructureHasItsChip()
	{
		_ = await AddRecentAsync("Old Layout", new DateTime(2026, 11, 27, 8, 0, 0, DateTimeKind.Utc), EngineIds.Trle, new FixtureOptions { LegacyStructure = true });
		_ = await AddRecentAsync("New Layout", new DateTime(2026, 11, 27, 7, 0, 0, DateTimeKind.Utc));

		await Page.RefreshAsync();

		StartPageProjectRow[] rows = [.. Page.Items.OfType<StartPageProjectRow>()];

		Assert.AreEqual("TombIDE.Shell.StartPage.Legacy", rows.Single(static row => row.Name == "Old Layout").ChipText);
		Assert.AreEqual(string.Empty, rows.Single(static row => row.Name == "New Layout").ChipText);
		Assert.IsFalse(rows.Single(static row => row.Name == "Old Layout").IsMissing, "It opens normally.");
	}

	[TestMethod]
	public async Task EveryRowShowsTheIconOfTheLauncherAndTheBadgeOfTheEngine()
	{
		_ = await AddRecentAsync("Sunken Archive", DateTime.UtcNow, EngineIds.Trng);

		await Page.RefreshAsync();

		var row = Page.Items.OfType<StartPageProjectRow>().Single();

		Assert.AreEqual("TRNG", row.EngineName);
		Assert.AreEqual(Core.Engines.EngineCatalog.BuiltIn.Get(EngineIds.Trng).LevelBadge, row.EngineBadge);
		Assert.IsNotNull(row.LauncherPath);
		Assert.IsTrue(File.Exists(row.LauncherPath), "The icon comes from a file that is there.");
	}

	[TestMethod]
	public async Task TheSelectedProjectStaysSelectedWhenTheListIsBuiltAgain()
	{
		_ = await AddRecentAsync("First", new DateTime(2026, 11, 27, 10, 0, 0, DateTimeKind.Utc));
		_ = await AddRecentAsync("Second", new DateTime(2026, 11, 27, 9, 0, 0, DateTimeKind.Utc));

		await Page.RefreshAsync();

		Assert.AreEqual("First", Page.SelectedProject?.Name, "The first project is selected.");

		Page.SelectedProject = Page.Items.OfType<StartPageProjectRow>().Single(static row => row.Name == "Second");

		await Page.RefreshAsync();

		Assert.AreEqual("Second", Page.SelectedProject?.Name);
	}

	[TestMethod]
	public async Task ASearchChoosesNoOtherProject()
	{
		_ = await AddRecentAsync("First", new DateTime(2026, 11, 27, 10, 0, 0, DateTimeKind.Utc));
		_ = await AddRecentAsync("Second", new DateTime(2026, 11, 27, 9, 0, 0, DateTimeKind.Utc));

		await Page.RefreshAsync();

		Page.SelectedProject = Page.Items.OfType<StartPageProjectRow>().Single(static row => row.Name == "Second");
		Page.SearchText = "Sec";
		await Page.Refreshed;
		Assert.AreEqual("Second", Page.SelectedProject?.Name);

		Page.SearchText = "First";
		await Page.Refreshed;
		Assert.AreEqual(1, Page.Items.OfType<StartPageProjectRow>().Count());
		Assert.IsNull(Page.SelectedProject);
		Assert.IsFalse(Page.OpenSelectedCommand.CanExecute(null), "The button does not open a project that the user did not choose.");

		Page.SearchText = string.Empty;
		await Page.Refreshed;
		Assert.AreEqual("Second", Page.SelectedProject?.Name);

		// A project that is chosen among the matches is the chosen one from then on.
		Page.SearchText = "First";
		await Page.Refreshed;
		Page.SelectedProject = Page.Items.OfType<StartPageProjectRow>().Single();
		Assert.IsTrue(Page.OpenSelectedCommand.CanExecute(null));
		Page.SearchText = string.Empty;
		await Page.Refreshed;
		Assert.AreEqual("First", Page.SelectedProject?.Name);
	}

	[TestMethod]
	public async Task RenameAndOpenFolderOfTheSelectedProjectAreForThatProject()
	{
		string file = await AddRecentAsync("Sunken Archive", DateTime.UtcNow);

		await Page.RefreshAsync();

		await RunAsync(Page.RenameSelectedCommand);

		Assert.AreEqual(1, _parts.Dialogs.RenameDialogs.Count);
		Assert.AreEqual("Sunken Archive", _parts.Dialogs.RenameDialogs[0].Name);

		Page.Items.OfType<StartPageProjectRow>().Single().OpenFolderCommand.Execute(null);

		CollectionAssert.AreEqual(new[] { Path.GetDirectoryName(file)! }, _parts.Starter.Folders);
	}

	[TestMethod]
	public async Task ARenamedRecentProjectShowsItsNewNameAfterTheListChanges()
	{
		_ = await AddRecentAsync("Sunken Archive", DateTime.UtcNow);

		await Page.RefreshAsync();

		_parts.Dialogs.RenameAnswer = dialog =>
		{
			dialog.Name = "Sunken Vault";

			return true;
		};

		await RunAsync(Page.RenameSelectedCommand);
		await Page.RefreshAsync();

		Assert.AreEqual("Sunken Vault", Page.Items.OfType<StartPageProjectRow>().Single().Name);
	}

	[TestMethod]
	public async Task DroppingAProjectFileOpensItAndOtherFilesDoNothing()
	{
		string file = _parts.CreateProject("Dropped Project");

		await Page.HandleDropAsync([Path.Combine(_parts.Workspace.Root, "readme.txt")]);

		Assert.AreEqual(0, _parts.Shell.Sessions.Count);

		await Page.HandleDropAsync([Path.Combine(_parts.Workspace.Root, "readme.txt"), file]);

		Assert.AreEqual("Dropped Project", _parts.Shell.ActiveSession?.Name);
	}

	[TestMethod]
	public async Task ShowingTheStartPageReadsTheListAgain()
	{
		await Page.RefreshAsync();

		Assert.IsTrue(Page.IsFirstRun);

		_ = await AddRecentAsync("Added Elsewhere", DateTime.UtcNow);

		_parts.Shell.ShowStartPage();

		await WaitUntilAsync(() => Page.HasProjects);

		Assert.AreEqual(1, Page.Items.OfType<StartPageProjectRow>().Count());
	}

	private static async Task WaitUntilAsync(Func<bool> condition)
	{
		for (int attempt = 0; attempt < 200 && !condition(); attempt++)
			await Task.Delay(20);

		Assert.IsTrue(condition(), "Timed out.");
	}

	// The commands of the rows are async commands; a test awaits them.
	private static Task RunAsync(ICommand command)
		=> command is IAsyncRelayCommand async ? async.ExecuteAsync(null) : Task.Run(() => command.Execute(null));
}
