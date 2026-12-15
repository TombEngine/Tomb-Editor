using TombIDE.Core.Updates;
using TombIDE.Presentation.Shell;
using EngineIds = TombIDE.Fixtures.EngineIds;

namespace TombIDE.Core.Tests.Shell;

/// <summary>
/// The title bar (plan step 4.2a): the project actions that show for the project in front, their tooltips, and the Help button.
/// </summary>
[TestClass]
public class TitleBarTests
{
	private ShellParts _parts = null!;

	[TestInitialize]
	public void Create()
		=> _parts = new ShellParts();

	[TestCleanup]
	public void Delete()
		=> _parts.Dispose();

	[TestMethod]
	public async Task TheProjectActionsShowOnlyForAProjectInFront()
	{
		Assert.IsFalse(_parts.TitleBar.HasProject);

		await _parts.OpenAsync("Verdant Temple", EngineIds.Ten);

		Assert.IsTrue(_parts.TitleBar.HasProject);

		_parts.Shell.ShowStartPage();

		Assert.IsFalse(_parts.TitleBar.HasProject, "The start page has no project to launch.");
	}

	[TestMethod]
	public async Task TheTooltipsNameTheProjectAndTheKey()
	{
		await _parts.OpenAsync("Verdant Temple", EngineIds.Ten);

		StringAssert.Contains(_parts.TitleBar.LaunchGameTooltip, "Verdant Temple");
		StringAssert.Contains(_parts.TitleBar.LaunchGameTooltip, "F4");
		StringAssert.Contains(_parts.TitleBar.OpenProjectFolderTooltip, "Shift+Alt+R");
		StringAssert.Contains(_parts.Switcher.Tooltip, "Ctrl+Alt+P");
	}

	[TestMethod]
	public void TheHelpMenuOpensTheReleasesAndShowsOnlyTheSharedAboutWindow()
	{
		_parts.TitleBar.CheckForUpdatesCommand.Execute(null);

		CollectionAssert.AreEqual(new[] { ShellLinks.Releases }, _parts.Starter.Addresses);

		_parts.TitleBar.AboutCommand.Execute(null);

		Assert.AreEqual(1, _parts.Prompts.AboutShown, "The shared About window is shown once.");
		Assert.AreEqual(0, _parts.Prompts.Information.Count, "The title bar has no About message box of its own.");
	}

	[TestMethod]
	public void ABrowserThatCannotBeStartedIsNotACrash()
	{
		_parts.Starter.Failure = new IOException("no browser");

		_parts.TitleBar.CheckForUpdatesCommand.Execute(null);

		Assert.AreEqual(0, _parts.Starter.Addresses.Count);
		Assert.AreEqual(1, _parts.Prompts.Information.Count, "The user is told the address instead.");
		StringAssert.Contains(_parts.Prompts.Information[0], "CheckForUpdatesNoBrowser");
	}

	[TestMethod]
	public void AnInstalledIdeThatIsUpToDate_SaysSo()
	{
		_parts.Updater.Check = new AppUpdateCheck(AppUpdateState.UpToDate, "2.1.5", null, "stable", null);

		_parts.TitleBar.CheckForUpdatesCommand.Execute(null);

		Assert.AreEqual(0, _parts.Starter.Addresses.Count, "No page opens when the updater answers.");
		StringAssert.Contains(_parts.Prompts.Information.Single(), "UpdateUpToDate");
	}

	[TestMethod]
	public void AFailedCheck_IsAnError()
	{
		_parts.Updater.Check = new AppUpdateCheck(AppUpdateState.Failed, "2.1.5", null, "stable", "offline");

		_parts.TitleBar.CheckForUpdatesCommand.Execute(null);

		StringAssert.Contains(_parts.Prompts.Errors.Single(), "UpdateCheckFailed");
	}

	[TestMethod]
	public void AnUpdateThatTheUserDeclines_IsNotDownloaded()
	{
		_parts.Updater.Check = new AppUpdateCheck(AppUpdateState.Available, "2.1.5", "2.1.6", "stable", null);
		_parts.Prompts.ConfirmAnswer = false;

		_parts.TitleBar.CheckForUpdatesCommand.Execute(null);

		StringAssert.Contains(_parts.Prompts.Confirmations.Single(), "UpdateAvailable");
		Assert.AreEqual(0, _parts.Updater.Downloaded);
		Assert.AreEqual(0, _parts.Updater.Applied);
	}

	[TestMethod]
	public void AnUpdate_WaitsForTheOtherToolsThatStayOpen()
	{
		_parts.Updater.Check = new AppUpdateCheck(AppUpdateState.Available, "2.1.5", "2.1.6", "stable", null);
		_parts.Updater.StillOpen = ["WadTool: WadTool has unsaved work."];

		_parts.TitleBar.CheckForUpdatesCommand.Execute(null);

		Assert.AreEqual(1, _parts.Updater.Downloaded);
		Assert.AreEqual(1, _parts.Updater.OthersAsked);
		Assert.AreEqual(0, _parts.Updater.Applied);
		StringAssert.Contains(_parts.Prompts.Information.Single(), "UpdateToolsStayOpen");
		Assert.AreEqual(0, _parts.Host.Exits);
	}

	[TestMethod]
	public void AnUpdateThatCanProceed_IsAppliedOnExitAndTheIdeExits()
	{
		_parts.Updater.Check = new AppUpdateCheck(AppUpdateState.Available, "2.1.5", "2.1.6", "stable", null);

		_parts.TitleBar.CheckForUpdatesCommand.Execute(null);

		Assert.AreEqual(1, _parts.Updater.Applied);
		Assert.AreEqual(1, _parts.Host.Exits);
	}

	[TestMethod]
	public void ACheckThatThrows_IsAnErrorAndNotACrash()
	{
		_parts.Updater.CheckFailure = new TaskCanceledException("timed out");

		_parts.TitleBar.CheckForUpdatesCommand.Execute(null);

		StringAssert.Contains(_parts.Prompts.Errors.Single(), "UpdateCheckFailed");
	}

	[TestMethod]
	public void AFailedDownload_AsksNoOtherToolToClose()
	{
		_parts.Updater.Check = new AppUpdateCheck(AppUpdateState.Available, "2.1.5", "2.1.6", "stable", null);
		_parts.Updater.DownloadFailure = new InvalidDataException("bad checksum");

		_parts.TitleBar.CheckForUpdatesCommand.Execute(null);

		StringAssert.Contains(_parts.Prompts.Errors.Single(), "UpdateDownloadFailed");
		Assert.AreEqual(0, _parts.Updater.OthersAsked);
		Assert.AreEqual(0, _parts.Updater.Applied);
		Assert.AreEqual(0, _parts.Host.Exits);
	}
}
