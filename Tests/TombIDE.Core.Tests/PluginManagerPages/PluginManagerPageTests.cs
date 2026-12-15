using TombIDE.Core.PluginManager;
using TombIDE.Core.Projects;
using TombIDE.Core.Tests.Shell;
using TombIDE.Core.Tests.Support;
using TombIDE.Fixtures;
using TombIDE.Presentation.PluginManager;
using TombIDE.Presentation.Shell;
using TombIDE.Presentation.Shell.Commands;
using TombIDE.Presentation.Shell.Pages;
using EngineIds = TombIDE.Fixtures.EngineIds;

namespace TombIDE.Core.Tests.PluginManagerPages;

/// <summary>
/// The Plugin Manager (plan step 7.1, design V17, V17b): the list with the display names, the install from a zip file, a folder or a drop with its progress in the row, the removal through the
/// recycle bin, the deployment, the search, and what the studio of the session is told. The real plugin service works on a TRNG project that was generated in a temporary folder; the recycle bin,
/// the dialogs and the studio are fakes.
/// </summary>
[TestClass]
public class PluginManagerPageTests
{
	private readonly RecordingScriptRequests _scripts = new();

	private ShellParts _parts = null!;

	[TestInitialize]
	public void Create()
	{
		_parts = new ShellParts(static self => self.StandardPages());
		_parts.Studios.Configure = studio => studio.ScriptRequests = _scripts;

		_ = Directory.CreateDirectory(_parts.Workspace.PathOf("ide/NGC"));
	}

	[TestCleanup]
	public void Delete()
		=> _parts.Dispose();

	private string Mnemonics => _parts.Workspace.PathOf("ide/NGC");

	private async Task<(ProjectSessionViewModel Session, PluginManagerPageViewModel Page)> OpenAsync(Action<Project>? prepare = null)
	{
		ProjectSessionViewModel session = await _parts.OpenAsync("Sunken Archive", EngineIds.Trng);

		prepare?.Invoke(session.Session.Project);

		Assert.IsTrue(session.NavigateTo(ShellPageIds.Plugins));

		var page = (PluginManagerPageViewModel)session.CurrentPage!;

		await page.Loaded;

		return (session, page);
	}

	private static string WritePlugin(Project project, string name, string? displayName = null, string? description = null, string dllText = "dll v1", string? markdown = null)
	{
		string folder = Path.Combine(project.PluginsDirectory!, name);

		_ = FixtureProjects.WriteText(folder, name + ".dll", dllText);

		if (displayName is not null)
			_ = FixtureProjects.WriteText(folder, name + ".btn", "NAME#" + displayName);

		if (description is not null)
			_ = FixtureProjects.WriteText(folder, name + ".txt", description);

		if (markdown is not null)
			_ = FixtureProjects.WriteText(folder, name + ".md", markdown);

		return folder;
	}

	private string MakeZip(string name, string displayName = "Lantern Light Effects")
		=> Zips.Write(_parts.Workspace.PathOf("zips/" + name + ".zip"), [(name + ".dll", "library of " + name), (name + ".btn", "NAME#" + displayName), (name + ".script", "script of " + name)]);

	private static string[] Names(PluginListViewModel list)
		=> [.. list.Items.Select(static row => row.Name)];

	private ShellCommand FindCommand(string id)
		=> _parts.Shell.Commands.Find(id) ?? throw new AssertFailedException(id + " is a command of the registry.");

	[TestMethod]
	public async Task TheListShowsTheDisplayNamesInOrderAndTheDllNameUnderThem()
	{
		(_, PluginManagerPageViewModel page) = await OpenAsync(static project =>
		{
			_ = WritePlugin(project, "plugin_zebra", "Zebra Crossing");
			_ = WritePlugin(project, "plugin_lanterns", "Lantern Light Effects");
			_ = WritePlugin(project, "plugin_plain");
		});

		CollectionAssert.AreEqual(new[] { "Lantern Light Effects", "plugin_plain.dll", "Zebra Crossing" }, Names(page.List));
		Assert.AreEqual("plugin_lanterns.dll", page.List.Items[0].DllText);
		Assert.IsTrue(page.List.Items[0].HasDllText);
		Assert.IsFalse(page.List.Items[1].HasDllText, "A plugin without a display name shows its DLL file name as its name and no second line.");
		Assert.AreEqual("TombIDE.Shell.Modes.Plugins.Context(3)", page.Context);
		Assert.AreEqual("TombIDE.Shell.Modes.Plugins.Title", page.Title);
		Assert.IsNull(page.List.SelectedRow);
		Assert.IsFalse(page.Details.HasSelection);
	}

	[TestMethod]
	public async Task OpeningThePageDeploysThePluginsAndTellsTheStudio()
	{
		(ProjectSessionViewModel session, PluginManagerPageViewModel page) = await OpenAsync(static project =>
			_ = WritePlugin(project, "plugin_lanterns", "Lantern Light Effects"));

		Assert.IsTrue(page.List.Items[0].IsDeployed);
		Assert.IsTrue(File.Exists(Path.Combine(session.Session.Project.EngineRoot, "plugin_lanterns.dll")), "The library is in the engine folder.");
		CollectionAssert.Contains(_scripts.Calls, "plugins changed");
		Assert.IsFalse(page.List.IsBusy);
		Assert.IsTrue(page.CanLeave);
	}

	[TestMethod]
	public async Task AnEmptyPluginsFolderTakesThePluginsOfAnOlderInstall()
	{
		_ = FixtureProjects.WriteText(_parts.Workspace.PathOf("ide/TRNG Plugins/plugin_old"), "plugin_old.dll", "an old plugin");

		// An older install kept the libraries in the engine folder and the plugins in the IDE: the plugins that the engine folder names are taken from there.
		(_, PluginManagerPageViewModel page) = await OpenAsync(static project =>
			_ = FixtureProjects.WriteText(project.EngineRoot, "plugin_old.dll", "an old plugin"));

		CollectionAssert.AreEqual(new[] { "plugin_old.dll" }, Names(page.List));
		StringAssert.Contains(_parts.StatusBar.Message, "TombIDE.Shell.PluginManager.Migration.One(1)");
	}

	[TestMethod]
	public async Task AProjectWithNoPluginsShowsTheEmptyStateWithTheTilesAndNoSearch()
	{
		(_, PluginManagerPageViewModel page) = await OpenAsync();

		Assert.IsTrue(page.List.IsEmpty);
		Assert.IsFalse(page.List.HasPlugins, "The search is disabled while the list is empty.");
		Assert.AreEqual(2, page.List.Tiles.Count);
		Assert.AreSame(page.List.InstallArchiveCommand, page.List.Tiles[0].Command);
		Assert.AreSame(page.List.InstallFolderCommand, page.List.Tiles[1].Command);
		Assert.AreEqual("TombIDE.Shell.Modes.Plugins.Context(0)", page.Context);
		Assert.IsTrue(page.List.InstallArchiveCommand.CanExecute(null));
		Assert.IsTrue(page.List.RefreshCommand.CanExecute(null));
		Assert.IsFalse(page.List.RemoveCommand.CanExecute(null), "Nothing is selected.");
	}

	[TestMethod]
	public async Task TheSearchNarrowsTheListByNameAndFileName()
	{
		(_, PluginManagerPageViewModel page) = await OpenAsync(static project =>
		{
			_ = WritePlugin(project, "plugin_zebra", "Zebra Crossing");
			_ = WritePlugin(project, "plugin_lanterns", "Lantern Light Effects");
			_ = WritePlugin(project, "plugin_weather", "Weather Effects");
		});

		page.List.SearchText = "effects";

		CollectionAssert.AreEqual(new[] { "Lantern Light Effects", "Weather Effects" }, Names(page.List));
		Assert.AreEqual("TombIDE.Shell.PluginManager.SearchCount(2|3)", page.List.SearchCountText);

		page.List.SearchText = "plugin_zeb";

		CollectionAssert.AreEqual(new[] { "Zebra Crossing" }, Names(page.List), "The DLL file name is searched too.");

		page.List.SearchText = "nothing like it";

		Assert.IsTrue(page.List.HasNoMatches);

		page.List.ClearSearchCommand.Execute(null);

		Assert.AreEqual(3, page.List.Items.Count);
		Assert.AreEqual(string.Empty, page.List.SearchCountText);
	}

	[TestMethod]
	public async Task TheDetailsShowTheSelectedPluginAndItsDescription()
	{
		(_, PluginManagerPageViewModel page) = await OpenAsync(static project =>
		{
			_ = WritePlugin(project, "plugin_lanterns", "Lantern Light Effects", markdown: "# Lanterns\r\n\r\nAdds **flickering** lights.");
			_ = WritePlugin(project, "plugin_plain", description: "Plain text\r\nwith its own line breaks.");
			_ = WritePlugin(project, "plugin_silent");
			_ = WritePlugin(project, "plugin_zmarks", description: "# Marks\r\n- in a text file\r\n**stay marks**");
		});

		page.List.SelectedRow = page.List.Items[0];

		Assert.IsTrue(page.Details.HasSelection);
		Assert.AreEqual("TombIDE.Shell.PluginManager.Details.Header(Lantern Light Effects)", page.Details.HeaderText);
		Assert.AreEqual("Lantern Light Effects", page.Details.Title);
		Assert.AreEqual("plugin_lanterns.dll", page.Details.DllName);
		Assert.IsTrue(page.Details.IsMarkdown, "A description from a .md file is rendered as Markdown.");
		Assert.IsFalse(page.Details.IsPlainText);

		page.List.SelectedRow = page.List.Items[1];

		Assert.IsTrue(page.Details.HasDescription);
		Assert.IsFalse(page.Details.IsMarkdown, "Plain text is shown as it is.");
		Assert.IsTrue(page.Details.IsPlainText);

		page.List.SelectedRow = page.List.Items[2];

		Assert.IsFalse(page.Details.HasDescription);
		Assert.IsFalse(page.Details.IsPlainText);
		Assert.IsFalse(page.Details.HasLogo);

		page.List.SelectedRow = page.List.Items[3];

		Assert.AreEqual("# Marks\r\n- in a text file\r\n**stay marks**", page.Details.Description, "The text of a .txt file is kept as it is.");
		Assert.IsTrue(page.Details.IsPlainText, "The file extension decides, not the marks in the text: a .txt file is never rendered as Markdown.");
		Assert.IsFalse(page.Details.IsMarkdown);

		page.List.SelectedRow = null;

		Assert.IsFalse(page.Details.HasSelection);
		Assert.AreEqual("TombIDE.Shell.PluginManager.Details.HeaderNone", page.Details.HeaderText);
	}

	[TestMethod]
	public async Task ThePluginThatShipsAnImageHasABanner()
	{
		(_, PluginManagerPageViewModel page) = await OpenAsync(static project =>
		{
			string folder = WritePlugin(project, "plugin_lanterns", "Lantern Light Effects");

			File.WriteAllBytes(Path.Combine(folder, "banner.png"), [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 0]);
		});

		page.List.SelectedRow = page.List.Items[0];

		Assert.IsTrue(page.Details.HasLogo);
		Assert.IsTrue(page.Details.LogoPath!.EndsWith("banner.png", StringComparison.Ordinal));
	}

	[TestMethod]
	public async Task InstallingFromAnArchiveInstallsDeploysAndAddsTheScriptReferences()
	{
		(ProjectSessionViewModel session, PluginManagerPageViewModel page) = await OpenAsync();

		_parts.Dialogs.PickedFile = MakeZip("plugin_lanterns");
		_scripts.Calls.Clear();

		await page.List.InstallArchiveCommand.ExecuteAsync(null);

		Assert.AreEqual(1, page.List.Items.Count);
		Assert.AreEqual("Lantern Light Effects", page.List.SelectedRow?.Name, "The installed plugin is selected.");
		Assert.IsTrue(page.List.SelectedRow!.IsDeployed);
		Assert.IsFalse(page.List.IsEmpty);
		Assert.IsTrue(File.Exists(Path.Combine(session.Session.Project.EngineRoot, "plugin_lanterns.dll")));
		Assert.IsTrue(File.Exists(Path.Combine(Mnemonics, "plugin_lanterns.script")), "The script file of the plugin is in the folder of the plugin mnemonics.");

		// The plugin is named in the script and has its string, and the studio then reads the mnemonics again.
		CollectionAssert.AreEqual(new[] { "plugin plugin_lanterns", "plugins changed" }, _scripts.Calls);
		StringAssert.Contains(_parts.StatusBar.Message, "TombIDE.Shell.PluginManager.Install.Status.Installed(Lantern Light Effects)");
		Assert.IsFalse(page.List.IsBusy);
		Assert.IsFalse(_parts.StatusBar.HasProgress, "The mini progress bar of the status bar is gone.");
		Assert.AreEqual(0, _parts.Prompts.Errors.Count);
	}

	[TestMethod]
	public async Task InstallingFromAFolderAndFromADropAreTheSameInstall()
	{
		(_, PluginManagerPageViewModel page) = await OpenAsync();

		string folder = _parts.Workspace.PathOf("sources/plugin_source");

		_ = FixtureProjects.WriteText(folder, "plugin_source.dll", "library of the source");
		_ = FixtureProjects.WriteText(folder, "plugin_source.btn", "NAME#Source Plugin");

		_parts.Dialogs.PickedFolder = folder;

		await page.List.InstallFolderCommand.ExecuteAsync(null);

		CollectionAssert.AreEqual(new[] { "Source Plugin" }, Names(page.List));

		await page.List.InstallDroppedAsync([MakeZip("plugin_dropped", "Dropped Plugin"), _parts.Workspace.PathOf("zips/not-a-plugin.txt")]);

		CollectionAssert.AreEqual(new[] { "Dropped Plugin", "Source Plugin" }, Names(page.List));
		CollectionAssert.AreEqual(new[] { "plugin plugin_source", "plugins changed", "plugin plugin_dropped", "plugins changed" }, _scripts.Calls.Skip(_scripts.Calls.IndexOf("plugin plugin_source")).ToArray());
	}

	[TestMethod]
	public async Task ADropThatHoldsNoPluginSourceSaysSo()
	{
		(_, PluginManagerPageViewModel page) = await OpenAsync();

		await page.List.InstallDroppedAsync([_parts.Workspace.PathOf("zips/missing.txt")]);

		Assert.IsTrue(page.List.IsEmpty);
		StringAssert.Contains(_parts.StatusBar.Message, "TombIDE.Shell.PluginManager.Drop.Nothing");
	}

	[TestMethod]
	public async Task ASourceThatIsNotAPluginIsAnErrorAndChangesNothing()
	{
		(_, PluginManagerPageViewModel page) = await OpenAsync();

		_parts.Dialogs.PickedFile = Zips.Write(_parts.Workspace.PathOf("zips/empty.zip"), [("readme.txt", "no library here")]);
		_scripts.Calls.Clear();

		await page.List.InstallArchiveCommand.ExecuteAsync(null);

		Assert.IsTrue(page.List.IsEmpty);
		Assert.AreEqual(1, _parts.Prompts.Errors.Count);
		StringAssert.Contains(_parts.Prompts.Errors[0], "TombIDE.Shell.PluginManager.Error.NoLibrary(empty.zip");
		Assert.AreEqual(0, _scripts.Calls.Count, "The scripts are not touched.");
		Assert.IsFalse(page.List.IsBusy);
	}

	[TestMethod]
	public async Task AnInstallThatRunsHoldsThePageAndShowsItsProgressInItsOwnRow()
	{
		(ProjectSessionViewModel session, PluginManagerPageViewModel page) = await OpenAsync(static project =>
			_ = WritePlugin(project, "plugin_alpha", "Alpha Plugin"));

		var gated = new GatedPluginService(_parts.Plugins.Inner);

		_parts.Plugins.Inner = gated;
		_parts.Dialogs.PickedFile = MakeZip("plugin_lanterns");

		Task install = page.List.InstallArchiveCommand.ExecuteAsync(null);

		await gated.Started.Task;

		// The row of the plugin has the step and the bar, between the plugins that sort around its name, and the page cannot be left meanwhile.
		PluginRowViewModel row = page.List.Items.Single(static candidate => candidate.IsInstalling);

		Assert.AreEqual("plugin_lanterns", row.Name, "Until the plugin is read the row is named after what is installed from.");
		Assert.AreEqual(0.4, row.InstallFraction, 0.0001);
		Assert.AreEqual("TombIDE.Shell.PluginManager.Install.Step.Copying(40)", row.InstallText);
		Assert.IsTrue(row.CanCancelInstall);
		Assert.IsTrue(page.List.IsBusy);
		Assert.IsFalse(page.CanLeave);
		Assert.IsFalse(page.Session.CanLeaveCurrentPage);
		Assert.IsFalse(session.NavigateTo(ShellPageIds.Levels), "The project stays on the page while the install runs.");
		Assert.IsFalse(page.List.InstallArchiveCommand.CanExecute(null));
		Assert.IsFalse(page.List.RefreshCommand.CanExecute(null));
		Assert.IsTrue(page.List.CancelInstallCommand.CanExecute(null));
		Assert.IsTrue(_parts.StatusBar.HasProgress);
		Assert.AreEqual(0.4, _parts.StatusBar.Progress, 0.0001);

		gated.Gate.SetResult();

		await install;

		Assert.IsFalse(page.List.Items.Any(static candidate => candidate.IsInstalling));
		Assert.IsTrue(page.CanLeave);
		CollectionAssert.AreEqual(new[] { "Alpha Plugin", "Lantern Light Effects" }, Names(page.List));
	}

	[TestMethod]
	public async Task CancelInstallStopsTheInstallAndLeavesTheProjectAsItWas()
	{
		(_, PluginManagerPageViewModel page) = await OpenAsync();

		var gated = new GatedPluginService(_parts.Plugins.Inner);

		_parts.Plugins.Inner = gated;
		_parts.Dialogs.PickedFile = MakeZip("plugin_lanterns");
		_scripts.Calls.Clear();

		Task install = page.List.InstallArchiveCommand.ExecuteAsync(null);

		await gated.Started.Task;

		page.List.CancelInstallCommand.Execute(null);

		await install;

		Assert.IsTrue(page.List.IsEmpty);
		Assert.IsFalse(page.List.IsBusy);
		Assert.IsTrue(page.CanLeave);
		Assert.AreEqual(0, _scripts.Calls.Count);
		Assert.AreEqual(0, _parts.Prompts.Errors.Count);
		StringAssert.Contains(_parts.StatusBar.Message, "TombIDE.Shell.PluginManager.Install.Status.Canceled(plugin_lanterns)");
		Assert.IsFalse(Directory.Exists(Path.Combine(page.Session.Session.Project.PluginsDirectory!, "plugin_lanterns")));
	}

	[TestMethod]
	public async Task OnceTheFilesAreBeingCopiedIntoTheProjectCancelingIsOff()
	{
		(_, PluginManagerPageViewModel page) = await OpenAsync();

		var gated = new GatedPluginService(_parts.Plugins.Inner) { Committed = true };

		_parts.Plugins.Inner = gated;
		_parts.Dialogs.PickedFile = MakeZip("plugin_lanterns");

		Task install = page.List.InstallArchiveCommand.ExecuteAsync(null);

		await gated.Started.Task;

		Assert.IsFalse(page.List.Items.Single(static row => row.IsInstalling).CanCancelInstall);
		Assert.IsFalse(page.List.CancelInstallCommand.CanExecute(null));

		gated.Gate.SetResult();

		await install;
	}

	[TestMethod]
	public async Task RemovingAskedFirstThenMovesThePluginIntoTheRecycleBinAndTellsTheStudio()
	{
		(ProjectSessionViewModel session, PluginManagerPageViewModel page) = await OpenAsync(static project =>
		{
			_ = WritePlugin(project, "plugin_lanterns", "Lantern Light Effects");
			_ = WritePlugin(project, "plugin_weather", "Weather Effects");
		});

		page.List.SelectedRow = page.List.Items[0];
		_parts.Prompts.ConfirmAnswer = false;
		_scripts.Calls.Clear();

		await page.List.RemoveCommand.ExecuteAsync(null);

		Assert.AreEqual(1, _parts.Prompts.Confirmations.Count, "The question names the plugin.");
		StringAssert.Contains(_parts.Prompts.Confirmations[0], "Lantern Light Effects");
		Assert.AreEqual(2, page.List.Items.Count, "Cancel removes nothing.");
		Assert.AreEqual(0, _parts.Recycler.Recycled.Count);

		_parts.Prompts.ConfirmAnswer = true;

		await page.List.RemoveCommand.ExecuteAsync(null);

		CollectionAssert.AreEqual(new[] { "Weather Effects" }, Names(page.List));
		Assert.AreEqual("Weather Effects", page.List.SelectedRow?.Name, "The next plugin is selected.");
		CollectionAssert.AreEquivalent(
			new[] { Path.Combine(session.Session.Project.EngineRoot, "plugin_lanterns.dll"), Path.Combine(session.Session.Project.PluginsDirectory!, "plugin_lanterns") },
			_parts.Recycler.Recycled);
		CollectionAssert.Contains(_scripts.Calls, "plugins changed");
		StringAssert.Contains(_parts.StatusBar.Message, "TombIDE.Shell.PluginManager.Remove.Status(Lantern Light Effects)");
	}

	[TestMethod]
	public async Task APluginThatCannotBeMovedIntoTheRecycleBinIsAnErrorAndStaysInTheList()
	{
		(_, PluginManagerPageViewModel page) = await OpenAsync(static project =>
			_ = WritePlugin(project, "plugin_lanterns", "Lantern Light Effects"));

		page.List.SelectedRow = page.List.Items[0];
		_parts.Recycler.Fail = true;

		await page.List.RemoveCommand.ExecuteAsync(null);

		Assert.AreEqual(1, page.List.Items.Count);
		Assert.AreEqual(1, _parts.Prompts.Errors.Count);
		StringAssert.Contains(_parts.Prompts.Errors[0], "TombIDE.Shell.PluginManager.Error.RemoveFailed");
		Assert.IsFalse(page.List.IsBusy);
	}

	[TestMethod]
	public async Task ALibraryThatTheGameHoldsLeavesThePluginWithInstallInItsRowUntilItIsDeployed()
	{
		(ProjectSessionViewModel session, PluginManagerPageViewModel page) = await OpenAsync(static project =>
			_ = WritePlugin(project, "plugin_lanterns", "Lantern Light Effects"));

		string deployed = Path.Combine(session.Session.Project.EngineRoot, "plugin_lanterns.dll");

		// The plugin changes in its folder, and the game has the old library open.
		_ = WritePlugin(session.Session.Project, "plugin_lanterns", "Lantern Light Effects", dllText: "dll v2 with another size");

		using (var held = new FileStream(deployed, FileMode.Open, FileAccess.Read, FileShare.None))
		{
			await page.List.RefreshCommand.ExecuteAsync(null);

			Assert.IsTrue(page.List.Items[0].NeedsDeploy, "The plugin is in the project and not deployed.");
			Assert.IsFalse(page.List.Items[0].IsDeployed);
			StringAssert.Contains(_parts.StatusBar.Message, "TombIDE.Shell.PluginManager.Refresh.NotDeployed");
			Assert.AreEqual(0, _parts.Prompts.Errors.Count, "A refresh that cannot deploy is told in the status bar.");

			page.List.SelectedRow = page.List.Items[0];

			Assert.IsTrue(page.List.DeployCommand.CanExecute(null));
			GC.KeepAlive(held);
		}

		await page.List.DeployCommand.ExecuteAsync(null);

		Assert.IsTrue(page.List.Items[0].IsDeployed);
		Assert.IsFalse(page.List.DeployCommand.CanExecute(null));
		Assert.AreEqual(0, _parts.Prompts.Errors.Count);
	}

	[TestMethod]
	public async Task OpenPluginFolderShowsTheFolderOfTheSelectedPlugin()
	{
		(ProjectSessionViewModel session, PluginManagerPageViewModel page) = await OpenAsync(static project =>
			_ = WritePlugin(project, "plugin_lanterns", "Lantern Light Effects"));

		Assert.IsFalse(page.List.OpenFolderCommand.CanExecute(null));

		page.List.SelectedRow = page.List.Items[0];
		page.List.OpenFolderCommand.Execute(null);

		CollectionAssert.AreEqual(new[] { Path.Combine(session.Session.Project.PluginsDirectory!, "plugin_lanterns") }, _parts.Starter.Folders);
	}

	[TestMethod]
	public async Task TheButtonOfMorePluginsOpensTheOnePageOfTheEngine()
	{
		(_, PluginManagerPageViewModel page) = await OpenAsync();

		Assert.IsTrue(page.HasDownloadLink);
		Assert.IsFalse(page.HasSeveralDownloadSources, "One place is a button that opens its page, with no list.");

		page.DownloadCommand.Execute(null);

		Assert.AreEqual(1, _parts.Starter.Addresses.Count);
		Assert.IsTrue(_parts.Starter.Addresses[0].StartsWith("https://", StringComparison.Ordinal));
		Assert.IsFalse(page.IsDownloadMenuOpen);
	}

	[TestMethod]
	public async Task SeveralPlacesOfPluginsAreAListUnderTheButton_EachWithItsLabelAndItsDomain()
	{
		(ProjectSessionViewModel session, _) = await OpenAsync();

		var page = new PluginManagerPageViewModel(
			session,
			_parts.PluginServices,
			[new("Plugin forum", "https://www.example.org/plugins/index.html"), new("Archive", "https://files.example.net/p?x=1")]);

		Assert.IsTrue(page.HasDownloadLink);
		Assert.IsTrue(page.HasSeveralDownloadSources);
		CollectionAssert.AreEqual(new[] { "Plugin forum", "Archive" }, page.DownloadSources.Select(static source => source.Label).ToArray(), "The order of the engine data.");
		CollectionAssert.AreEqual(new[] { "example.org", "files.example.net" }, page.DownloadSources.Select(static source => source.Domain).ToArray(), "The domain has no leading www.");

		page.DownloadCommand.Execute(null);

		Assert.IsTrue(page.IsDownloadMenuOpen, "The button opens the list in place of a page.");
		Assert.AreEqual(0, _parts.Starter.Addresses.Count);

		page.OpenDownloadSourceCommand.Execute(page.DownloadSources[1]);

		CollectionAssert.AreEqual(new[] { "https://files.example.net/p?x=1" }, _parts.Starter.Addresses.ToArray());
		Assert.IsFalse(page.IsDownloadMenuOpen, "A place that is picked closes the list.");

		page.DownloadCommand.Execute(null);
		page.DownloadCommand.Execute(null);

		Assert.IsFalse(page.IsDownloadMenuOpen, "The button opens the list and closes it again.");
	}

	[TestMethod]
	public async Task AnEngineWithNoPlaceOfPluginsHasNoButton()
	{
		(ProjectSessionViewModel session, _) = await OpenAsync();

		var page = new PluginManagerPageViewModel(session, _parts.PluginServices, []);

		Assert.IsFalse(page.HasDownloadLink);
		Assert.IsFalse(page.DownloadCommand.CanExecute(null));
	}

	[TestMethod]
	public async Task TheCommandsAreInTheRegistryAndWorkOnlyWhileThePluginManagerIsInFront()
	{
		(ProjectSessionViewModel session, PluginManagerPageViewModel page) = await OpenAsync(static project =>
			_ = WritePlugin(project, "plugin_lanterns", "Lantern Light Effects"));

		foreach (string id in new[] { ShellCommandIds.PluginInstallArchive, ShellCommandIds.PluginInstallFolder, ShellCommandIds.PluginRefresh, ShellCommandIds.PluginOpenFolder, ShellCommandIds.PluginRemove, ShellCommandIds.PluginDownload })
		{
			ShellCommand command = _parts.Shell.Commands.Find(id) ?? throw new AssertFailedException(id + " is a command of the registry.");

			Assert.AreEqual(ShellCommandCategories.Plugins, command.Category);
		}

		ShellCommand refresh = FindCommand(ShellCommandIds.PluginRefresh);
		ShellCommand remove = FindCommand(ShellCommandIds.PluginRemove);
		ShellCommand download = FindCommand(ShellCommandIds.PluginDownload);

		Assert.IsTrue(refresh.Command.CanExecute(null));
		Assert.IsTrue(download.Command.CanExecute(null));
		Assert.IsFalse(remove.Command.CanExecute(null), "No plugin is selected.");

		page.List.SelectedRow = page.List.Items[0];

		Assert.IsTrue(remove.Command.CanExecute(null));

		Assert.IsTrue(session.NavigateTo(ShellPageIds.Levels));

		Assert.IsFalse(refresh.Command.CanExecute(null), "The commands of the Plugin Manager are for the Plugin Manager.");
		Assert.IsFalse(remove.Command.CanExecute(null));
	}

	[TestMethod]
	public void TheKeyOfAPluginCommandWorksInTheListOfPluginsOnly()
	{
		CollectionAssert.AreEqual(new[] { ShellPageCommands.PluginListScope }, ShellPageCommands.GetKeyScopes(ShellCommandIds.PluginRemove).ToArray());
		CollectionAssert.AreEqual(new[] { ShellPageCommands.PluginListScope }, ShellPageCommands.GetKeyScopes(ShellCommandIds.PluginOpenFolder).ToArray());
		Assert.AreEqual(0, ShellPageCommands.GetKeyScopes(ShellCommandIds.PluginRefresh).Count);
		CollectionAssert.AreEqual(new[] { ShellPageCommands.LevelListScope }, ShellPageCommands.GetKeyScopes(ShellCommandIds.LevelDelete).ToArray());
	}

	[TestMethod]
	public async Task DeleteRemovesTheSelectedPluginAsItDeletesTheSelectedLevelInTheLevelManager()
	{
		// The registry gives a chord to one command: Delete belongs to one command that the page in front answers with its own (design V17: "Del removes").
		Assert.AreEqual("Delete", ShellShortcuts.GetDefaultText(ShellCommandIds.DeleteSelected));
		Assert.AreEqual(string.Empty, ShellShortcuts.GetDefaultText(ShellCommandIds.LevelDelete));
		Assert.AreEqual(string.Empty, ShellShortcuts.GetDefaultText(ShellCommandIds.PluginRemove));
		Assert.AreEqual(0, ShellShortcuts.FindConflicts().Count);
		CollectionAssert.AreEquivalent(new[] { ShellPageCommands.LevelListScope, ShellPageCommands.PluginListScope }, ShellPageCommands.GetKeyScopes(ShellCommandIds.DeleteSelected).ToArray());

		(ProjectSessionViewModel session, PluginManagerPageViewModel page) = await OpenAsync(static project =>
			_ = WritePlugin(project, "plugin_lanterns", "Lantern Light Effects"));
		ShellCommand delete = FindCommand(ShellCommandIds.DeleteSelected);

		Assert.IsFalse(delete.Command.CanExecute(null), "No plugin is selected.");

		page.List.SelectedRow = page.List.Items[0];

		Assert.IsTrue(delete.Command.CanExecute(null));
		Assert.AreEqual("Delete", page.List.RemoveShortcut);
		StringAssert.EndsWith(page.List.RemoveTooltip, "(Delete)");

		_parts.Prompts.ConfirmAnswer = true;
		delete.Command.Execute(null);

		await (page.List.RemoveCommand.ExecutionTask ?? Task.CompletedTask);

		Assert.AreEqual(1, _parts.Prompts.Confirmations.Count, "Delete asks first, as the button does.");
		Assert.AreEqual(0, page.List.PluginCount);
		Assert.AreEqual(2, _parts.Recycler.Recycled.Count, "The folder and the deployed library.");

		// In the Level Manager the same key deletes the selected level.
		Assert.IsTrue(session.NavigateTo(ShellPageIds.Levels));

		var levels = (IPageCommandSource)(session.CurrentPage ?? throw new AssertFailedException("The Level Manager is shown."));

		Assert.AreSame(levels.FindCommand(ShellCommandIds.LevelDelete), levels.FindCommand(ShellCommandIds.DeleteSelected));
	}

	[TestMethod]
	public async Task OnlyAnEngineWithPluginsOffersThePluginManager()
	{
		ProjectSessionViewModel trng = await _parts.OpenAsync("With Plugins", EngineIds.Trng);
		ProjectSessionViewModel trle = await _parts.OpenAsync("Without Plugins", EngineIds.Trle);

		CollectionAssert.Contains(trng.GetModePageIds().ToList(), ShellPageIds.Plugins);
		CollectionAssert.DoesNotContain(trle.GetModePageIds().ToList(), ShellPageIds.Plugins);
	}
}
