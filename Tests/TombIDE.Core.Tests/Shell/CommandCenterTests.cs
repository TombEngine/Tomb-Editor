using Nickelony.Toolkit.QuickPick;
using TombIDE.Presentation.Shell;
using TombIDE.Presentation.Shell.CommandCenter;
using TombIDE.Presentation.Shell.Commands;
using TombIDE.Presentation.Shell.Pages;
using EngineIds = TombIDE.Fixtures.EngineIds;

namespace TombIDE.Core.Tests.Shell;

/// <summary>
/// The Command Center (plan step 4.2b, design V24): the modes of its quick pick, the items that they list, and what accepting an item does. The providers are called directly; the controller and
/// the popup need a UI thread and are looked at in the real window.
/// </summary>
[TestClass]
public class CommandCenterTests
{
	private ShellParts _parts = null!;

	[TestInitialize]
	public void Create()
		=> _parts = new ShellParts([new EmptySessionPageFactory(), new TestPageFactory(ShellPageIds.Script), new TestPageFactory(ShellPageIds.Plugins)]);

	[TestCleanup]
	public void Delete()
		=> _parts.Dispose();

	private ShellGoToQuickPickProvider GoTo()
		=> new(_parts.Shell, _parts.Text);

	private ShellCommandsQuickPickProvider Commands()
		=> new(_parts.Shell.Commands, _parts.Shortcuts, _parts.Text);

	private ProjectsQuickPickProvider Projects()
		=> new(_parts.Shell, _parts.Recents, new TombIDE.Core.Recents.RecentProjectSummaryReader(TombIDE.Core.Engines.EngineCatalog.BuiltIn), _parts.Text);

	private static Task<IReadOnlyList<QuickPickItem>> ListAsync(IQuickPickProvider provider)
		=> provider.GetItemsAsync(new QuickPickRequest(string.Empty, []));

	private static Task AcceptAsync(IQuickPickProvider provider, QuickPickItem item)
		=> provider.AcceptAsync(new QuickPickAcceptRequest(item, string.Empty));

	[TestMethod]
	public void TheModesHaveTheirPrefixes()
	{
		Assert.AreEqual(string.Empty, GoTo().Prefix);
		Assert.AreEqual(">", Commands().Prefix);
		Assert.AreEqual("project ", Projects().Prefix);
	}

	[TestMethod]
	public void TheBoxNamesTheKeysOfTheFirstModeAndOfTheCommands()
	{
		CommandCenterViewModel center = _parts.TitleBar.CommandCenter;

		Assert.AreEqual("TombIDE.Shell.CommandCenter.Placeholder", center.Placeholder);
		Assert.AreEqual("Ctrl+P", center.Hint);
		StringAssert.Contains(center.Tooltip, "Ctrl+P");
		StringAssert.Contains(center.Tooltip, "Ctrl+Shift+P");
	}

	[TestMethod]
	public async Task TheFirstModeListsTheStartPageAlone_WhenNoProjectIsOpen()
	{
		IReadOnlyList<QuickPickItem> items = await ListAsync(GoTo());

		CollectionAssert.AreEqual(new[] { "TombIDE.Shell.Switcher.StartPage" }, items.Select(static item => item.Label).ToArray());
	}

	[TestMethod]
	public async Task TheFirstModeListsThePagesOfTheProjectInFrontAndGoesToThem()
	{
		ProjectSessionViewModel session = await _parts.OpenAsync("Verdant Temple", EngineIds.Ten);

		IReadOnlyList<QuickPickItem> items = await ListAsync(GoTo());

		CollectionAssert.Contains(items.Select(static item => item.Key).ToArray(), "page:" + ShellPageIds.Script);
		CollectionAssert.Contains(items.Select(static item => item.Key).ToArray(), "start-page");
		Assert.IsTrue(items.All(item => item.Key == "start-page" || item.Description == "Verdant Temple"), "Each page is named after the project that it is for.");

		await AcceptAsync(GoTo(), items.Single(static item => item.Key == "page:" + ShellPageIds.Script));

		Assert.AreEqual(ShellPageIds.Script, session.Navigation.Current?.PageId);

		await AcceptAsync(GoTo(), items.Single(static item => item.Key == "start-page"));

		Assert.IsTrue(_parts.Shell.IsStartPageShown);
	}

	[TestMethod]
	public async Task TheCommandsModeListsEveryCommandWithItsShortcutAndSaysWhichCannotRun()
	{
		IReadOnlyList<QuickPickItem> items = await ListAsync(Commands());

		Assert.AreEqual(_parts.Shell.Commands.Commands.Count, items.Count);

		QuickPickItem launch = items.Single(static item => item.Key == ShellCommandIds.LaunchGame);

		Assert.AreEqual("F4", launch.TrailingText);
		Assert.AreEqual("TombIDE.Shell.Commands.Categories.Game", launch.Description, "The category follows the title.");
		Assert.AreEqual("TombIDE.Shell.Commands.Categories.Navigation", items.Single(static item => item.Key == ShellCommandIds.GoToAnything).Description);
		Assert.IsFalse(launch.IsEnabled, "Launch Game cannot run with no project in front; the row is dimmed.");
		Assert.IsTrue(items.Single(static item => item.Key == ShellCommandIds.NewProject).IsEnabled);

		await _parts.OpenAsync("Verdant Temple", EngineIds.Ten);

		items = await ListAsync(Commands());

		Assert.IsTrue(items.Single(static item => item.Key == ShellCommandIds.LaunchGame).IsEnabled);
	}

	[TestMethod]
	public async Task AcceptingACommandRunsTheCommandOfTheShell()
	{
		IReadOnlyList<QuickPickItem> items = await ListAsync(Commands());

		// The import asks for the program of the game first (the file dialog is the previous step of the page).
		_parts.Dialogs.PickedFile = Path.Combine(Path.GetDirectoryName(_parts.CreateProject("Imported Game"))!, "PLAY.exe");

		await AcceptAsync(Commands(), items.Single(static item => item.Key == ShellCommandIds.ImportProject));

		Assert.AreEqual(StartPageKind.ImportProject, _parts.Shell.StartPage.Kind);

		await AcceptAsync(Commands(), items.Single(static item => item.Key == ShellCommandIds.Exit));

		Assert.AreEqual(1, _parts.Host.Exits);
	}

	[TestMethod]
	public async Task ACommandThatCannotRunIsNotRunByAcceptingIt()
	{
		IReadOnlyList<QuickPickItem> items = await ListAsync(Commands());

		await AcceptAsync(Commands(), items.Single(static item => item.Key == ShellCommandIds.LaunchGame));

		Assert.AreEqual(0, _parts.Starter.Programs.Count);
	}

	[TestMethod]
	public async Task TheProjectsModeListsTheOpenProjectsFirstAndThenTheRecentOnes()
	{
		ProjectSessionViewModel first = await _parts.OpenAsync("Verdant Temple", EngineIds.Ten);
		await _parts.OpenAsync("Sunken Archive", EngineIds.Trng);

		_ = await _parts.Shell.CloseSessionAsync(first);
		_ = await _parts.OpenAsync("Copper Mines", EngineIds.Tr2x);

		IReadOnlyList<QuickPickItem> items = await ListAsync(Projects());

		CollectionAssert.AreEqual(new[] { "Sunken Archive", "Copper Mines", "Verdant Temple" }, items.Select(static item => item.Label).ToArray());
		CollectionAssert.AreEqual(new[] { "open", "open", "recent" }, items.Select(static item => item.Group?.Id ?? string.Empty).ToArray());
		Assert.AreEqual("Tomb Engine", items[2].Description, "A recent project shows the engine that its file names.");
	}

	[TestMethod]
	public async Task AcceptingAnOpenProjectSwitchesToItAndARecentOneOpensIt()
	{
		ProjectSessionViewModel first = await _parts.OpenAsync("Verdant Temple", EngineIds.Ten);
		await _parts.OpenAsync("Sunken Archive", EngineIds.Trng);

		IReadOnlyList<QuickPickItem> items = await ListAsync(Projects());

		await AcceptAsync(Projects(), items.Single(static item => item.Label == "Verdant Temple"));

		Assert.AreSame(first, _parts.Shell.ActiveSession);

		_ = await _parts.Shell.CloseSessionAsync(first);

		items = await ListAsync(Projects());

		await AcceptAsync(Projects(), items.Single(static item => item.Group?.Id == "recent"));

		Assert.AreEqual("Verdant Temple", _parts.Shell.ActiveSession?.Name);
	}

	[TestMethod]
	public void EveryCommandOfTheCatalogHasAnIdThatTheTableOfShortcutsMayUse()
	{
		string[] ids = [.. _parts.Shell.Commands.Commands.Select(static command => command.Id)];

		CollectionAssert.AreEqual(ids.Distinct(StringComparer.Ordinal).ToArray(), ids, "An id is in the catalog once.");

		foreach (string id in ShellShortcuts.Defaults.Keys)
			CollectionAssert.Contains(ids, id, "A shortcut belongs to a command that exists.");
	}
}
