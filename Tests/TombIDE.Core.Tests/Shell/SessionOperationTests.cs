using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using TombIDE.Core.Tests.GamePage;
using TombIDE.Core.Tests.Support;
using TombIDE.Fixtures;
using TombIDE.Presentation.Game;
using TombIDE.Presentation.LevelManager;
using TombIDE.Presentation.PluginManager;
using TombIDE.Presentation.Shell;
using TombIDE.Presentation.Shell.Pages;
using EngineIds = TombIDE.Fixtures.EngineIds;

namespace TombIDE.Core.Tests.Shell;

/// <summary>
/// An operation on a project that no page runs, such as an engine update of an agent: the project is busy until it ends, as it is while a page runs one.
/// </summary>
[TestClass]
public class SessionOperationTests
{
	private const string s_refusal = "TombIDE.Shell.Busy.Message(Verdant Temple|Publish Project)";

	[TestMethod]
	public async Task AProjectWithAnOperationIsNotClosedRenamedOrBuilt_AndIsFreeAfterwards()
	{
		using var parts = new ShellParts(static self => self.StandardPages());

		ProjectSessionViewModel session = await parts.OpenAsync("Verdant Temple");
		var levels = (LevelManagerPageViewModel)(session.CurrentPage ?? throw new AssertFailedException("No page."));

		await levels.Loaded;

		using (session.BeginOperation("Update Engine"))
		{
			Assert.IsTrue(session.HasOperation);
			Assert.IsFalse(session.CanLeaveCurrentPage);
			Assert.AreEqual("Update Engine", session.BusyTitle);
			_ = Assert.ThrowsException<InvalidOperationException>(() => session.BeginOperation("Publish"));

			Assert.IsFalse(await parts.RenameFlow.RenameAsync(parts.Shell, session.ProjectFile));
			Assert.AreEqual(1, parts.Prompts.Information.Count, "The user is told why.");
			Assert.AreEqual(0, parts.Dialogs.RenameDialogs.Count);

			await levels.Build.RebuildAllAsync();

			Assert.AreEqual(0, parts.Builder.Requests.Count, "No level is built into the folder that the operation changes.");
			Assert.IsFalse(await parts.Shell.CloseSessionAsync(session));
			CollectionAssert.Contains(parts.Shell.Sessions, session);
		}

		Assert.IsFalse(session.HasOperation);
		Assert.IsTrue(session.CanLeaveCurrentPage);
		Assert.IsTrue(await parts.Shell.CloseSessionAsync(session));
	}

	[TestMethod]
	public async Task AnOperationThatStartsWhileTheRenameDialogIsOpenStopsTheRename()
	{
		using var parts = new ShellParts(static self => self.StandardPages());

		ProjectSessionViewModel session = await parts.OpenAsync("Verdant Temple");
		IDisposable? operation = null;

		parts.Dialogs.RenameAnswer = dialog =>
		{
			dialog.Name = "Verdant Palace";
			operation = session.BeginOperation("Update Engine");

			return true;
		};

		Assert.IsFalse(await parts.RenameFlow.RenameAsync(parts.Shell, session.ProjectFile));
		Assert.AreEqual("Verdant Temple", session.Name);
		Assert.AreEqual(1, parts.Prompts.Information.Count);

		operation?.Dispose();
	}

	[TestMethod]
	public async Task TheLevelManagerChangesNothingDuringAnOperation()
	{
		using var parts = new ShellParts(static self => self.StandardPages());

		ProjectSessionViewModel session = await parts.OpenAsync("Verdant Temple");
		var page = (LevelManagerPageViewModel)(session.CurrentPage ?? throw new AssertFailedException("No page."));

		await page.Loaded;

		string[] before = [.. session.Session.Project.ListLevels().Select(static level => level.Name)];
		LevelRowViewModel first = page.List.AllRows[0];

		page.List.SelectedRow = first;

		using (session.BeginOperation("Publish Project"))
		{
			await page.List.DeleteCommand.ExecuteAsync(null);
			await page.List.RenameCommand.ExecuteAsync(null);
			await page.List.MoveRowAsync(first, before.Length);
			await page.Details.ChooseFileAsync(null);
			await page.DeleteLogsCommand.ExecuteAsync(null);

			Assert.AreEqual(s_refusal, parts.StatusBar.Message);
		}

		Assert.AreEqual(0, parts.Prompts.Confirmations.Count, "Nothing is asked that would then be refused.");
		Assert.AreEqual(0, parts.Dialogs.LevelRenameDialogs.Count);
		CollectionAssert.AreEqual(before, session.Session.Project.ListLevels().Select(static level => level.Name).ToArray());

		await page.List.DeleteCommand.ExecuteAsync(null);

		Assert.AreEqual(1, parts.Prompts.Confirmations.Count, "The page works again when the operation has ended.");
	}

	[TestMethod]
	[DataRow(false)]
	[DataRow(true)]
	public async Task ThePagesThatAddALevelAddNoneDuringAnOperation_AndDoItAfterwards(bool isImport)
	{
		using var parts = new ShellParts(static self => self.StandardPages());

		ProjectSessionViewModel session = await parts.OpenAsync("Verdant Temple");
		int before = session.Session.Project.ListLevels().Count;

		if (isImport)
			Assert.IsTrue(session.NavigateTo(ShellPageIds.ImportLevel, Prj2Fixtures.Write(parts.Workspace.PathOf("downloads/Glass Observatory.prj2"))));
		else
			Assert.IsTrue(session.NavigateTo(ShellPageIds.NewLevel));

		ShellPageViewModel page = session.CurrentPage ?? throw new AssertFailedException("No page.");
		IAsyncRelayCommand submit = page is ImportLevelPageViewModel import ? import.ImportCommand : ((NewLevelPageViewModel)page).CreateCommand;

		using (session.BeginOperation("Publish Project"))
		{
			await submit.ExecuteAsync(null);

			Assert.AreEqual(s_refusal, parts.StatusBar.Message);
			Assert.AreEqual(before, session.Session.Project.ListLevels().Count);
			Assert.AreSame(page, session.CurrentPage, "The form stays as it was filled in.");
		}

		await submit.ExecuteAsync(null);

		Assert.AreEqual(before + 1, session.Session.Project.ListLevels().Count);
	}

	[TestMethod]
	public async Task TheSessionSaysWhatKeepsItsProjectBusy_WhenItIsAsked()
	{
		using var parts = new ShellParts(static self => self.StandardPages());

		ProjectSessionViewModel other = await parts.OpenAsync("Salt Cellar");
		ProjectSessionViewModel session = await parts.OpenAsync("Verdant Temple");

		using (session.BeginOperation("Publish Project"))
		{
			Assert.AreEqual("Publish Project", parts.Messenger.Send(new SessionBusyRequest(session.Session)).Response);
			Assert.IsFalse(parts.Messenger.Send(new SessionBusyRequest(other.Session)).HasReceivedResponse, "Another project is free.");
		}

		Assert.IsFalse(parts.Messenger.Send(new SessionBusyRequest(session.Session)).HasReceivedResponse);
	}

	[TestMethod]
	public async Task ThePluginManagerInstallsAndRemovesNothingDuringAnOperation()
	{
		using var parts = new ShellParts(static self => self.StandardPages());

		ProjectSessionViewModel session = await parts.OpenAsync("Verdant Temple", EngineIds.Trng);
		string plugin = Path.Combine(session.Session.Project.PluginsDirectory ?? throw new AssertFailedException("No plugins folder."), "plugin_lanterns");

		_ = FixtureProjects.WriteText(plugin, "plugin_lanterns.dll", "dll");
		Assert.IsTrue(session.NavigateTo(ShellPageIds.Plugins));

		var page = (PluginManagerPageViewModel)(session.CurrentPage ?? throw new AssertFailedException("No page."));

		await page.Loaded;

		string dropped = parts.Workspace.PathOf("downloads/plugin_fog");

		_ = FixtureProjects.WriteText(dropped, "plugin_fog.dll", "dll");
		page.List.SelectedRow = page.List.AllRows[0];

		using (session.BeginOperation("Publish Project"))
		{
			await page.List.InstallDroppedAsync([dropped]);
			await page.List.RemoveCommand.ExecuteAsync(null);

			Assert.AreEqual(s_refusal, parts.StatusBar.Message);
			Assert.AreEqual(0, parts.Prompts.Confirmations.Count);
			Assert.AreEqual(1, page.List.PluginCount);
			Assert.IsTrue(Directory.Exists(plugin));
		}

		await page.List.InstallDroppedAsync([dropped]);

		Assert.AreEqual(2, page.List.PluginCount);
	}

	[TestMethod]
	public async Task TheGamePageChangesNoLauncherPictureOrSplashSettingDuringAnOperation()
	{
		using var harness = new GamePageHarness();

		GamePageViewModel page = await harness.OpenAsync(EngineIds.Trng);
		byte[] launcher = File.ReadAllBytes(Path.Combine(harness.Project.Root, "PLAY.exe"));
		int time = page.Splash.Settings.DisplayTimeMilliseconds;

		harness.Parts.Dialogs.LauncherRenameAnswer = static dialog =>
		{
			dialog.Name = "Cool Game";

			return true;
		};

		using (harness.Session.BeginOperation("Update Engine"))
		{
			page.Project.RenameLauncherCommand.Execute(null);
			await page.Icon.ChooseFileAsync(Path.Combine(RepositoryResources.TemplatesDirectory, "Defaults", "Game Icons", "TR4.ico"));
			await page.Splash.Picture.ChooseFileAsync(harness.UserFile("splash.bmp", [1, 2, 3]));
			page.Splash.DisplayTimeSeconds += 1;

			Assert.AreEqual("TombIDE.Shell.Busy.Message(Game Project|Update Engine)", harness.Parts.StatusBar.Message);
		}

		Assert.AreEqual(0, harness.Parts.Dialogs.LauncherRenameDialogs.Count);
		CollectionAssert.AreEqual(launcher, File.ReadAllBytes(Path.Combine(harness.Project.Root, "PLAY.exe")));
		Assert.IsNull(page.Splash.Picture.Notice);
		Assert.AreEqual(time, page.Splash.Settings.DisplayTimeMilliseconds, "The controls show the setting that the file has.");
		Assert.IsFalse(page.Splash.HasPendingSave);
	}
}
