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
		_parts = new ShellParts(static self => self.StandardPages());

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
		CollectionAssert.AreEqual(new[] { "levels", "script", "vscode", "game" }, await ModesOfAsync(EngineIds.Ten), "The Tomb Engine opens its scripts in the code editor, where TRNG has plugins.");
		CollectionAssert.AreEqual(new[] { "levels", "script", "plugins", "game" }, await ModesOfAsync(EngineIds.Trng));
		CollectionAssert.AreEqual(new[] { "levels", "script", "game" }, await ModesOfAsync(EngineIds.Tr2x), "An engine with neither has neither tile.");
	}

	[TestMethod]
	public async Task TheModeThatIsShownIsSelectedAndAPageChangeMovesTheSelection()
	{
		ProjectSessionViewModel session = await WithModes().OpenAsync("Verdant Temple", EngineIds.Ten);

		Assert.AreEqual("levels", Sidebar.Modes.Single(static mode => mode.IsSelected).Id, "A new project starts on the Level Manager.");

		_ = session.NavigateTo(ShellPageIds.Script);

		Assert.AreEqual("script", Sidebar.Modes.Single(static mode => mode.IsSelected).Id);

		Sidebar.Modes.Single(static mode => mode.Id == "game").Command.Execute(null);

		Assert.AreEqual("game", Sidebar.Modes.Single(static mode => mode.IsSelected).Id);
		Assert.AreEqual(ShellPageIds.Game, session.Navigation.Current?.PageId);
	}

	[TestMethod]
	public async Task TheScriptTileDrawsAttentionToNewContentUntilThePageIsOpened()
	{
		ProjectSessionViewModel session = await WithModes().OpenAsync("Verdant Temple", EngineIds.Ten);
		SidebarModeViewModel script = Sidebar.Modes.Single(static mode => mode.Id == "script");

		Assert.IsFalse(script.NeedsAttention);

		// The Level Manager is on screen: a level script was generated in the background.
		_parts.Studios.Studios["Verdant Temple"].ChangeExternalContent();

		Assert.IsTrue(session.ScriptNeedsAttention);
		Assert.IsTrue(script.NeedsAttention, "The Script tile pulses and keeps a dot.");
		Assert.IsFalse(Sidebar.Modes.Single(static mode => mode.Id == "levels").NeedsAttention, "Only the Script tile does.");

		_ = session.NavigateTo(ShellPageIds.Script);

		Assert.IsFalse(session.ScriptNeedsAttention, "Opening the page ends it.");
		Assert.IsFalse(script.NeedsAttention);

		// The page is on screen now, so the news is already in front of the user.
		_parts.Studios.Studios["Verdant Temple"].ChangeExternalContent();

		Assert.IsFalse(script.NeedsAttention);
	}

	[TestMethod]
	public async Task TheScriptTilePulsesOncePerPieceOfNewContentAndNotWhenTheSidebarIsMadeAgain()
	{
		ProjectSessionViewModel first = await WithModes().OpenAsync("Verdant Temple", EngineIds.Ten);
		SidebarModeViewModel script = Sidebar.Modes.Single(static mode => mode.Id == "script");

		_parts.Studios.Studios["Verdant Temple"].ChangeExternalContent();

		Assert.IsTrue(script.NeedsAttention);
		Assert.IsTrue(script.PulseRequested, "The new content makes the tile pulse.");
		Assert.IsFalse(first.ScriptPulsePending, "The pulse was handed to the tile.");
		Assert.AreEqual("TombIDE.Shell.Sidebar.NewContent", script.AttentionStatus, "A screen reader is told about the new content.");

		// Another project comes to the front and goes back: the sidebar is made again, and the dot stays without a pulse.
		_ = await _parts.OpenAsync("Sunken Archive", EngineIds.Trng);

		Assert.IsFalse(Sidebar.Modes.Single(static mode => mode.Id == "script").NeedsAttention, "The other project has none.");

		_parts.Shell.SwitchTo(first);

		SidebarModeViewModel again = Sidebar.Modes.Single(static mode => mode.Id == "script");

		Assert.AreNotSame(script, again, "The tiles were made again.");
		Assert.IsTrue(again.NeedsAttention, "The dot is still there.");
		Assert.IsFalse(again.PulseRequested, "It does not pulse again.");

		_parts.Shell.SwitchTo(_parts.Shell.Sessions.Single(static session => session.Name == "Sunken Archive"));
		_parts.Shell.SwitchTo(first);

		Assert.IsFalse(Sidebar.Modes.Single(static mode => mode.Id == "script").PulseRequested, "Not the second time either.");

		// New content while the dot is on: it pulses again.
		var changes = new List<bool>();
		SidebarModeViewModel tile = Sidebar.Modes.Single(static mode => mode.Id == "script");

		tile.PropertyChanged += (_, e) =>
		{
			if (e.PropertyName == nameof(SidebarModeViewModel.PulseRequested))
				changes.Add(tile.PulseRequested);
		};

		_parts.Studios.Studios["Verdant Temple"].ChangeExternalContent();

		CollectionAssert.AreEqual(new[] { true }, changes, "The pulse is asked for again.");
		Assert.IsTrue(tile.PulseRequested);
	}

	[TestMethod]
	public async Task AProjectInTheBackgroundKeepsTheAttentionUntilItsScriptPageIsShown()
	{
		ProjectSessionViewModel first = await WithModes().OpenAsync("Verdant Temple", EngineIds.Ten);

		_ = first.NavigateTo(ShellPageIds.Script);

		ProjectSessionViewModel second = await _parts.OpenAsync("Sunken Archive", EngineIds.Trng);

		_parts.Studios.Studios["Verdant Temple"].ChangeExternalContent();

		Assert.IsTrue(first.ScriptNeedsAttention, "Its Script page is not on screen while the other project is in front.");
		Assert.IsFalse(second.ScriptNeedsAttention);
		Assert.IsFalse(Sidebar.Modes.Single(static mode => mode.Id == "script").NeedsAttention, "The tile of the project in front is not affected.");

		_parts.Shell.SwitchTo(first);

		Assert.IsFalse(first.ScriptNeedsAttention, "Coming back to the Script page of the project shows it.");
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
		CollectionAssert.Contains(_parts.Prompts.Errors, "TombIDE.Shell.Sidebar.DuplicateShortcut");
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
	public async Task TheFlepShortcutIsAtTheTopWhenTheEngineFolderHasFlepExe()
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

		_parts.Shell.ShowStartPage();
		_parts.Shell.SwitchTo(ten);

		Assert.IsFalse(Sidebar.Shortcuts.Any(static shortcut => shortcut.IsFlep), "A project without flep.exe in its engine folder has no FLEP shortcut.");
	}

	[TestMethod]
	public async Task AnyEngineWithAFlepExeInItsFolderGetsTheFlepShortcut_TheTr4OfTheOldIdeIncluded()
	{
		ProjectSessionViewModel trle = await _parts.OpenAsync("Classic Level", EngineIds.Trle);

		Assert.IsFalse(trle.Session.Project.Engine.Features.Flep, "Only TRNG ships FLEP, so this engine has none of its own.");
		Assert.IsFalse(Sidebar.Shortcuts.Any(static shortcut => shortcut.IsFlep));

		File.WriteAllText(Path.Combine(trle.Session.Project.EngineRoot, "flep.exe"), "x");

		_parts.Shell.ShowStartPage();
		_parts.Shell.SwitchTo(trle);

		Assert.IsTrue(Sidebar.Shortcuts[0].IsFlep);
		Assert.AreEqual(Path.Combine(trle.Session.Project.EngineRoot, "flep.exe"), Sidebar.Shortcuts[0].Path);
	}

	[TestMethod]
	public async Task TheFlepShortcutFollowsARenamedProjectFolder()
	{
		string file = _parts.CreateProject("Sunken Archive", EngineIds.Trng);
		string oldRoot = Path.GetDirectoryName(file) ?? string.Empty;

		ProjectSessionViewModel session = (await _parts.Shell.OpenProjectAsync(file)).Session ?? throw new AssertFailedException("No session.");

		File.WriteAllText(Path.Combine(session.Session.Project.EngineRoot, "flep.exe"), "x");

		_parts.Shell.ShowStartPage();
		_parts.Shell.SwitchTo(session);

		string oldFlep = Sidebar.Shortcuts[0].Path;

		Assert.IsTrue(Sidebar.Shortcuts[0].IsFlep);
		StringAssert.StartsWith(oldFlep, oldRoot);

		_parts.Dialogs.RenameAnswer = dialog =>
		{
			dialog.Name = "Sunken Vault";

			return true;
		};

		Assert.IsTrue(await _parts.Shell.RenameProjectAsync(session.ProjectFile));

		SidebarShortcutViewModel flep = Sidebar.Shortcuts[0];

		Assert.IsTrue(flep.IsFlep);
		Assert.AreEqual(Path.Combine(session.Session.Project.EngineRoot, "flep.exe"), flep.Path, "The shortcut points into the renamed folder.");
		Assert.IsTrue(File.Exists(flep.Path));
	}
}
