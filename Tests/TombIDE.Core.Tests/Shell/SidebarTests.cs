using TombIDE.Core.Settings;
using TombIDE.Presentation.Shell;
using TombIDE.Presentation.Shell.Pages;
using TombIDE.Presentation.Shell.Sidebar;
using EngineIds = TombIDE.Fixtures.EngineIds;

namespace TombIDE.Core.Tests.Shell;

/// <summary>
/// The sidebar (plan step 4.3, design V07, [SHELL-MODES] and [SHELL-SHORTCUTS]): the modes of the project in front, the program shortcuts, FLEP, and the status bar.
/// </summary>
[TestClass]
public class SidebarTests
{
	private ShellParts _parts = null!;

	private SidebarViewModel Sidebar => _parts.Sidebar;

	private static ISessionPageFactory[] Pages()
	{
		var text = new KeyLocalizer();

		return [new LevelManagerPageFactory(text), new ScriptPageFactory(text), new PluginManagerPageFactory(text), new UtilitiesPageFactory(text)];
	}

	[TestInitialize]
	public void Create()
		=> _parts = new ShellParts();

	[TestCleanup]
	public void Delete()
		=> _parts.Dispose();

	// A shell with the four mode pages, which the sidebar lists.
	private ShellParts WithModes()
	{
		_parts.Dispose();
		_parts = new ShellParts(Pages());

		return _parts;
	}

	private async Task<string[]> ModesOfAsync(string engineId)
	{
		await WithModes().OpenAsync("Project " + engineId, engineId);

		return [.. Sidebar.Modes.Select(static mode => mode.Id)];
	}

	[TestMethod]
	public void WithNoProjectThereAreNoModes()
	{
		Assert.AreEqual(0, Sidebar.Modes.Count);
		Assert.IsFalse(Sidebar.HasModes);
	}

	[TestMethod]
	public async Task TheModesAreInTheOrderOfTheSidebarAndDependOnTheEngine()
	{
		CollectionAssert.AreEqual(new[] { "levels", "script", "vscode", "utilities" }, await ModesOfAsync(EngineIds.Ten), "The Tomb Engine opens its scripts in the code editor, where TRNG has plugins.");
		CollectionAssert.AreEqual(new[] { "levels", "script", "plugins", "utilities" }, await ModesOfAsync(EngineIds.Trng));
		CollectionAssert.AreEqual(new[] { "levels", "script", "utilities" }, await ModesOfAsync(EngineIds.Tr2x), "An engine with neither has neither tile.");
	}

	[TestMethod]
	public async Task TheModeThatIsShownIsSelectedAndAPageChangeMovesTheSelection()
	{
		ProjectSessionViewModel session = await WithModes().OpenAsync("Verdant Temple", EngineIds.Ten);

		Assert.AreEqual("levels", Sidebar.Modes.Single(static mode => mode.IsSelected).Id, "A new project starts on the Level Manager.");

		_ = session.NavigateTo(ShellPageIds.Script);

		Assert.AreEqual("script", Sidebar.Modes.Single(static mode => mode.IsSelected).Id);

		Sidebar.Modes.Single(static mode => mode.Id == "utilities").Command.Execute(null);

		Assert.AreEqual("utilities", Sidebar.Modes.Single(static mode => mode.IsSelected).Id);
		Assert.AreEqual(ShellPageIds.Utilities, session.Navigation.Current?.PageId);
	}

	[TestMethod]
	public async Task ATileThatIsChosenAnnouncesTheSelectionAgainSoItsToggleButtonFollowsTheViewModel()
	{
		_ = await WithModes().OpenAsync("Verdant Temple", EngineIds.Ten);

		SidebarModeViewModel levels = Sidebar.Modes.Single(static mode => mode.Id == "levels");
		var announced = new List<string>();

		foreach (SidebarModeViewModel mode in Sidebar.Modes)
			mode.PropertyChanged += (_, e) => announced.Add(mode.Id + "." + e.PropertyName);

		// A click on the mode that is shown changes nothing in the view model, but the toggle button has unchecked itself.
		levels.Command.Execute(null);

		Assert.IsTrue(levels.IsSelected);
		CollectionAssert.Contains(announced, "levels.IsSelected", "The tile of the mode that is shown is told to be checked again.");
	}

	[TestMethod]
	public async Task EachProjectShowsItsOwnModes()
	{
		await WithModes().OpenAsync("Verdant Temple", EngineIds.Ten);
		await _parts.OpenAsync("Sunken Archive", EngineIds.Trng);

		Assert.IsTrue(Sidebar.Modes.Any(static mode => mode.Id == "plugins"));

		_parts.Shell.SwitchTo(_parts.Shell.Sessions[0]);

		Assert.IsFalse(Sidebar.Modes.Any(static mode => mode.Id == "plugins"));
		Assert.IsTrue(Sidebar.Modes.Any(static mode => mode.Id == "vscode"));

		_parts.Shell.ShowStartPage();

		Assert.AreEqual(0, Sidebar.Modes.Count, "The start page has the shortcuts of the suite only.");
	}

	[TestMethod]
	public async Task TheSidebarIsDisabledWhileTheProjectLoads()
	{
		TaskCompletionSource gate = new();

		WithModes().Preparation.Gate = gate;

		ProjectSessionViewModel session = await _parts.OpenAsync("Verdant Temple", EngineIds.Ten);

		Assert.IsFalse(Sidebar.IsEnabled);

		gate.SetResult();

		for (int attempt = 0; attempt < 100 && session.IsStarting; attempt++)
			await Task.Delay(20);

		Assert.IsTrue(Sidebar.IsEnabled);
	}

	[TestMethod]
	public async Task TheShortcutsStartWithTheToolsOfTheSuiteAndAreKeptInTheSettings()
	{
		string tool = Path.Combine(_parts.Workspace.Root, "Tool.exe");

		File.WriteAllText(tool, "x");

		bool added = await Sidebar.AddShortcutAsync(tool);

		Assert.IsTrue(added);
		CollectionAssert.AreEqual(new[] { tool }, Sidebar.Shortcuts.Select(static shortcut => shortcut.Path).ToArray());

		IdeSettings saved = await _parts.Settings.LoadAsync();

		CollectionAssert.AreEqual(new[] { tool }, saved.SidebarShortcuts?.ToArray());
	}

	[TestMethod]
	public async Task ADuplicateShortcutIsRefusedWithAMessage()
	{
		string tool = Path.Combine(_parts.Workspace.Root, "Tool.exe");

		File.WriteAllText(tool, "x");

		Assert.IsTrue(await Sidebar.AddShortcutAsync(tool));
		Assert.IsFalse(await Sidebar.AddShortcutAsync(tool.ToUpperInvariant()));
		Assert.AreEqual(1, Sidebar.Shortcuts.Count);
		CollectionAssert.Contains(_parts.Prompts.Errors, "Shell.Sidebar.DuplicateShortcut");
	}

	[TestMethod]
	public async Task AShortcutIsRemovedAndDragged()
	{
		string[] tools = [.. new[] { "A.exe", "B.exe", "C.exe" }.Select(name => Path.Combine(_parts.Workspace.Root, name))];

		foreach (string tool in tools)
		{
			File.WriteAllText(tool, "x");

			_ = await Sidebar.AddShortcutAsync(tool);
		}

		await Sidebar.MoveShortcutAsync(Sidebar.Shortcuts[2], 0);

		CollectionAssert.AreEqual(new[] { tools[2], tools[0], tools[1] }, Sidebar.Shortcuts.Select(static shortcut => shortcut.Path).ToArray());

		Sidebar.Shortcuts[1].RemoveCommand.Execute(null);

		CollectionAssert.AreEqual(new[] { tools[2], tools[1] }, Sidebar.Shortcuts.Select(static shortcut => shortcut.Path).ToArray());

		IdeSettings saved = await _parts.Settings.LoadAsync();

		CollectionAssert.AreEqual(new[] { tools[2], tools[1] }, saved.SidebarShortcuts?.ToArray(), "The order and the removal are kept.");
	}

	[TestMethod]
	public async Task ChoosingAShortcutStartsTheProgramInItsFolder()
	{
		string tool = Path.Combine(_parts.Workspace.Root, "Tool.exe");

		File.WriteAllText(tool, "x");

		_ = await Sidebar.AddShortcutAsync(tool);

		Sidebar.Shortcuts[0].LaunchCommand.Execute(null);

		Assert.AreEqual(1, _parts.Starter.Programs.Count);
		Assert.AreEqual(tool, _parts.Starter.Programs[0].FileName);
		Assert.AreEqual(_parts.Workspace.Root, _parts.Starter.Programs[0].WorkingDirectory);
	}

	[TestMethod]
	public async Task OnlyAFlepEngineGetsTheFlepShortcutAtTheTop()
	{
		string tool = Path.Combine(_parts.Workspace.Root, "Tool.exe");

		File.WriteAllText(tool, "x");

		_ = await Sidebar.AddShortcutAsync(tool);

		ProjectSessionViewModel trng = await _parts.OpenAsync("Sunken Archive", EngineIds.Trng);

		Assert.IsFalse(Sidebar.Shortcuts[0].IsFlep, "The project has no flep.exe yet.");

		File.WriteAllText(Path.Combine(trng.Session.Project.EngineRoot, "flep.exe"), "x");

		_parts.Shell.ShowStartPage();
		_parts.Shell.SwitchTo(trng);

		Assert.IsTrue(Sidebar.Shortcuts[0].IsFlep);
		Assert.IsFalse(Sidebar.Shortcuts[0].IsEditable, "FLEP is fixed: it cannot be removed or dragged.");
		Assert.AreEqual(2, Sidebar.Shortcuts.Count);

		ProjectSessionViewModel ten = await _parts.OpenAsync("Verdant Temple", EngineIds.Ten);

		File.WriteAllText(Path.Combine(ten.Session.Project.EngineRoot, "flep.exe"), "x");

		_parts.Shell.ShowStartPage();
		_parts.Shell.SwitchTo(ten);

		Assert.IsFalse(Sidebar.Shortcuts.Any(static shortcut => shortcut.IsFlep), "FLEP is hidden for the other engines.");
	}
}
