using CommunityToolkit.Mvvm.Input;
using TombIDE.Core.Engines;
using TombIDE.Presentation.Shell;
using TombIDE.Presentation.Shell.CommandCenter;
using TombIDE.Presentation.Shell.Switcher;
using EngineIds = TombIDE.Fixtures.EngineIds;

namespace TombIDE.Core.Tests.Shell;

/// <summary>
/// The logo button and its list: the project in front, the open and recent projects, the commands of the old File menu, and the filter.
/// </summary>
[TestClass]
public class SwitcherTests
{
	private ShellParts _parts = null!;

	private SwitcherViewModel Switcher => _parts.Switcher;

	[TestInitialize]
	public void Create()
		=> _parts = new ShellParts();

	[TestCleanup]
	public void Delete()
		=> _parts.Dispose();

	private static string[] Titles(IEnumerable<SwitcherEntry> entries)
		=> [.. entries.OfType<SwitcherCommandEntry>().Select(static entry => entry.Title)];

	[TestMethod]
	public void WithNoProjectOpenTheButtonReadsStartPage()
	{
		Assert.AreEqual("TombIDE.Shell.Switcher.StartPage", Switcher.Label);
		Assert.IsFalse(Switcher.HasActiveProject);
		Assert.IsNull(Switcher.ActiveBadge);
		Assert.IsFalse(Switcher.HasFilter);
	}

	[TestMethod]
	public void TheListAlwaysHasTheStartPageFirstAndTheCommandsOfTheOldFileMenu()
	{
		SwitcherEntry[] entries = [.. Switcher.Entries];

		Assert.IsInstanceOfType(entries[0], typeof(SwitcherCommandEntry), "Start Page is the first entry.");
		CollectionAssert.AreEqual(
			new[] { "TombIDE.Shell.Switcher.StartPage", "TombIDE.Shell.Switcher.NewProject", "TombIDE.Shell.Switcher.OpenProjectFile", "TombIDE.Shell.Switcher.ImportProject", "TombIDE.Shell.Switcher.Exit" },
			Titles(entries),
			"With no project there is nothing to close.");
		Assert.IsInstanceOfType(entries[^1], typeof(SwitcherHintEntry));
	}

	[TestMethod]
	public async Task AnOpenProjectIsNamedWithItsBadgeAndOffersCloseProject()
	{
		ProjectSessionViewModel session = await _parts.OpenAsync("Verdant Temple", EngineIds.Ten);

		Assert.AreEqual("Verdant Temple", Switcher.Label);
		Assert.AreEqual(EngineCatalog.BuiltIn.Get(EngineIds.Ten).LevelBadge, Switcher.ActiveBadge);
		Assert.AreEqual(session.EngineName, Switcher.ActiveEngineName);

		SwitcherProjectViewModel row = Switcher.Entries.OfType<SwitcherProjectViewModel>().Single();

		Assert.IsTrue(row.IsActive);
		Assert.AreEqual(session.Root, row.Detail, "The second line is the folder until the project has something to say.");
		StringAssert.Contains(Switcher.Entries.OfType<SwitcherHeadingEntry>().First().Text, "TombIDE.Shell.Switcher.OpenProjects(1)");

		SwitcherCommandEntry close = Switcher.Entries.OfType<SwitcherCommandEntry>().Single(static entry => entry.Title == "TombIDE.Shell.Switcher.CloseProject");

		Assert.AreEqual("Verdant Temple", close.Detail, "The entry names the project that it closes.");
	}

	[TestMethod]
	public async Task SwitchingProjectsMovesTheActiveRowAndTheButton()
	{
		await _parts.OpenAsync("Verdant Temple", EngineIds.Ten);
		await _parts.OpenAsync("Sunken Archive", EngineIds.Trng);

		Assert.AreEqual("Sunken Archive", Switcher.Label);
		CollectionAssert.AreEqual(new[] { "Verdant Temple", "Sunken Archive" }, Switcher.Entries.OfType<SwitcherProjectViewModel>().Select(static row => row.Name).ToArray());

		Switcher.Entries.OfType<SwitcherProjectViewModel>().First().SwitchCommand.Execute(null);

		Assert.AreEqual("Verdant Temple", Switcher.Label);
		Assert.AreEqual("Verdant Temple", Switcher.Entries.OfType<SwitcherProjectViewModel>().Single(static row => row.IsActive).Name);
	}

	[TestMethod]
	public async Task ChoosingTheStartPageClosesTheList()
	{
		await _parts.OpenAsync("Verdant Temple", EngineIds.Ten);

		Switcher.IsOpen = true;

		Assert.IsTrue(Switcher.IsOpen);

		Switcher.Entries.OfType<SwitcherCommandEntry>().First().Command!.Execute(null);

		Assert.IsFalse(Switcher.IsOpen, "The start page came to the front, so the choice is made.");
		Assert.AreEqual("TombIDE.Shell.Switcher.StartPage", Switcher.Label);
	}

	[TestMethod]
	public async Task TheCloseButtonOfARowClosesThatProjectOnly()
	{
		await _parts.OpenAsync("Verdant Temple", EngineIds.Ten);
		await _parts.OpenAsync("Sunken Archive", EngineIds.Trng);

		await ((IAsyncRelayCommand)Switcher.Entries.OfType<SwitcherProjectViewModel>().First().CloseCommand).ExecuteAsync(null);

		Assert.AreEqual("Sunken Archive", Switcher.Entries.OfType<SwitcherProjectViewModel>().Single().Name);
		Assert.AreEqual(1, _parts.Shell.Sessions.Count);
	}

	[TestMethod]
	public async Task MoreThanFiveOpenProjectsGiveTheListAFilterBox()
	{
		for (int i = 1; i <= SwitcherViewModel.FilterThreshold; i++)
			await _parts.OpenAsync("Temple " + i);

		Assert.IsFalse(Switcher.HasFilter, "Five projects fit.");

		await _parts.OpenAsync("Moss Garden 6");

		Assert.IsTrue(Switcher.HasFilter);

		Switcher.FilterText = "garden";

		Assert.AreEqual("Moss Garden 6", Switcher.Entries.OfType<SwitcherProjectViewModel>().Single().Name);

		Switcher.FilterText = "nothing like this";

		Assert.AreEqual(0, Switcher.Entries.OfType<SwitcherProjectViewModel>().Count());
		Assert.IsTrue(Switcher.Entries.OfType<SwitcherHintEntry>().Any(static entry => entry.Text == "TombIDE.Shell.Switcher.NoMatch"));

		Switcher.ClearFilterCommand.Execute(null);

		Assert.AreEqual(6, Switcher.Entries.OfType<SwitcherProjectViewModel>().Count());
	}

	[TestMethod]
	public async Task TheChosenRowIsChosenAgainWhenTheFilterShowsIt()
	{
		for (int i = 1; i <= 6; i++)
			await _parts.OpenAsync("Temple " + i);

		SwitcherEntry chosen = Switcher.Entries.OfType<SwitcherProjectViewModel>().Single(static row => row.Name == "Temple 3");

		Switcher.SelectedEntry = chosen;
		Switcher.FilterText = "Temple 3";
		Assert.AreSame(chosen, Switcher.SelectedEntry);

		Switcher.FilterText = "Temple 5";
		Assert.IsNull(Switcher.SelectedEntry, "The list does not show the row.");

		Switcher.FilterText = string.Empty;
		Assert.AreSame(chosen, Switcher.SelectedEntry);

		// The rows of the commands are made again with the list.
		Switcher.SelectedEntry = Switcher.Entries.OfType<SwitcherCommandEntry>().Single(static entry => entry.Title == "TombIDE.Shell.Switcher.NewProject");
		Switcher.FilterText = "Temple 3";
		Assert.AreEqual("TombIDE.Shell.Switcher.NewProject", (Switcher.SelectedEntry as SwitcherCommandEntry)?.Title);
	}

	[TestMethod]
	public void TheHintNamesThePrefixesOfTheCommandCenter()
	{
		string hint = Switcher.Entries.OfType<SwitcherHintEntry>().Last().Text;

		StringAssert.Contains(hint, CommandCenterModes.Projects);
		StringAssert.Contains(hint, CommandCenterModes.Commands);
	}

	[TestMethod]
	public async Task AnOpenProjectIsListedWithTheProgramWhoseIconItShows()
	{
		ProjectSessionViewModel session = await _parts.OpenAsync("Verdant Temple", EngineIds.Ten);

		SwitcherProjectViewModel row = Switcher.Entries.OfType<SwitcherProjectViewModel>().Single();

		await row.LauncherLoaded;

		Assert.AreEqual(session.Session.Project.FindLauncher(), row.LauncherPath);
		Assert.IsNotNull(row.LauncherPath, "The fixture project has a launcher.");
	}

	[TestMethod]
	public async Task ARecentProjectThatIsNotOpenIsListedWithItsEngine()
	{
		ProjectSessionViewModel first = await _parts.OpenAsync("Verdant Temple", EngineIds.Ten);
		await _parts.OpenAsync("Sunken Archive", EngineIds.Trng);

		_ = await _parts.Shell.CloseSessionAsync(first);

		await Switcher.RefreshRecentsAsync();

		SwitcherRecentViewModel recent = Switcher.Entries.OfType<SwitcherRecentViewModel>().Single();

		Assert.AreEqual("Verdant Temple", recent.Name);
		Assert.AreEqual(EngineCatalog.BuiltIn.Get(EngineIds.Ten).LevelBadge, recent.EngineBadge);
		Assert.AreEqual("Tomb Engine", recent.EngineName);
		Assert.AreEqual(Path.GetFileName(first.Session.Project.FindLauncher()), Path.GetFileName(recent.LauncherPath), "The row shows the icon of the game.");

		recent.OpenCommand.Execute(null);

		for (int attempt = 0; attempt < 100 && _parts.Shell.Sessions.Count < 2; attempt++)
			await Task.Delay(20);

		Assert.AreEqual("Verdant Temple", _parts.Shell.ActiveSession?.Name);
		Assert.AreEqual(0, Switcher.Entries.OfType<SwitcherRecentViewModel>().Count(), "An open project is not listed twice.");
	}

	[TestMethod]
	public void TheCommandsOfTheListRunTheCommandsOfTheShell()
	{
		SwitcherCommandEntry newProject = Switcher.Entries.OfType<SwitcherCommandEntry>().Single(static entry => entry.Title == "TombIDE.Shell.Switcher.NewProject");
		SwitcherCommandEntry import = Switcher.Entries.OfType<SwitcherCommandEntry>().Single(static entry => entry.Title == "TombIDE.Shell.Switcher.ImportProject");
		SwitcherCommandEntry exit = Switcher.Entries.OfType<SwitcherCommandEntry>().Single(static entry => entry.Title == "TombIDE.Shell.Switcher.Exit");

		newProject.Command!.Execute(null);

		Assert.AreEqual(StartPageKind.NewProject, _parts.Shell.StartPage.Kind);
		Assert.IsTrue(_parts.Shell.IsStartPageShown);

		_parts.Dialogs.PickedFile = Path.Combine(Path.GetDirectoryName(_parts.CreateProject("Imported Game"))!, "PLAY.exe");

		import.Command!.Execute(null);

		Assert.AreEqual(StartPageKind.ImportProject, _parts.Shell.StartPage.Kind);

		exit.Command!.Execute(null);

		Assert.AreEqual(1, _parts.Host.Exits);
	}

	[TestMethod]
	public void OnlyTheRowsThatCanBeChosenAreSelectable()
	{
		foreach (SwitcherEntry entry in Switcher.Entries)
		{
			bool isChoosable = entry is SwitcherCommandEntry or SwitcherProjectViewModel or SwitcherRecentViewModel;

			Assert.AreEqual(isChoosable, entry.IsSelectable, entry.GetType().Name);
			Assert.AreEqual(isChoosable, entry.Command is not null, entry.GetType().Name);
		}
	}

	[TestMethod]
	public async Task ACanceledProjectFilePickerOpensNothing()
	{
		_parts.Dialogs.PickedFile = null;

		Assert.IsNull(await _parts.Shell.OpenProjectFileAsync());
		Assert.AreEqual(0, _parts.Shell.Sessions.Count);
	}

	[TestMethod]
	public async Task OpeningAProjectFileOpensTheProjectThatThePickerGives()
	{
		_parts.Dialogs.PickedFile = _parts.CreateProject("Picked Project");

		ShellOpenOutcome? outcome = await _parts.Shell.OpenProjectFileAsync();

		Assert.IsNotNull(outcome);
		Assert.IsTrue(outcome.IsOpen);
		Assert.AreEqual("Picked Project", _parts.Shell.ActiveSession?.Name);
	}
}
