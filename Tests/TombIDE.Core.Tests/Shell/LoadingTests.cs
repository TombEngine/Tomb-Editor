using TombIDE.Core.Launching;
using TombIDE.Presentation.Shell;
using TombIDE.Presentation.Shell.Loading;
using TombIDE.Presentation.Shell.Pages;
using EngineIds = TombIDE.Fixtures.EngineIds;

namespace TombIDE.Core.Tests.Shell;

/// <summary>
/// The loading surface and the steps behind it (plan step 4.7, design V08, [SHELL-STARTUP-LOAD], [START-LAUNCHER-UPDATE]): the steps run in order and tick off, what they found goes to the status bar
/// and never interrupts, the content area shows the surface while the project starts, and Cancel stops the start, closes the project and shows the start page.
/// </summary>
[TestClass]
public class LoadingTests
{
	private ShellParts _parts = null!;

	[TestInitialize]
	public void Create()
		=> _parts = new ShellParts();

	[TestCleanup]
	public void Delete()
		=> _parts.Dispose();

	private static async Task WaitForStartAsync(ProjectSessionViewModel session)
	{
		for (int attempt = 0; attempt < 200 && session.IsStarting; attempt++)
			await Task.Delay(20);

		Assert.IsFalse(session.IsStarting, "The start did not end.");
	}

	[TestMethod]
	public async Task AStartedProjectHasEveryStepDoneAndFullProgress()
	{
		ProjectSessionViewModel session = await _parts.OpenAsync("Sunken Archive", EngineIds.Trng);

		await WaitForStartAsync(session);

		LoadingViewModel loading = session.Loading;

		Assert.IsTrue(loading.Steps.All(static step => step.IsDone), string.Join(", ", loading.Steps.Select(static step => step.Id + ":" + step.State)));
		Assert.AreEqual(100.0, loading.Progress, 0.001);
		Assert.AreEqual(1, _parts.LauncherUpdates.Checked.Count);
		CollectionAssert.AreEqual(new[] { "Sunken Archive" }, _parts.Preparation.Prepared);
	}

	[TestMethod]
	public async Task TheSurfaceNamesTheProjectItsFolderAndItsEngine()
	{
		ProjectSessionViewModel session = await _parts.OpenAsync("Sunken Archive", EngineIds.Trng);

		LoadingViewModel loading = session.Loading;

		Assert.AreEqual("TombIDE.Shell.Loading.Title(Sunken Archive)", loading.Title);
		StringAssert.Contains(loading.Subtitle, session.Root);
		StringAssert.Contains(loading.Subtitle, session.EngineName);
	}

	[TestMethod]
	public async Task WhileTheProjectStartsTheContentAreaShowsTheSurfaceAndThenThePage()
	{
		TaskCompletionSource gate = new();

		_parts.Preparation.Gate = gate;

		ProjectSessionViewModel session = await _parts.OpenAsync("Sunken Archive", EngineIds.Trng);

		Assert.IsTrue(session.IsStarting);
		Assert.AreSame(session.Loading, _parts.Shell.MainContent);
		Assert.IsTrue(session.Loading.Steps.Single(static step => step.Id == "files").IsCurrent, "The step that runs is marked.");
		Assert.IsFalse(_parts.Sidebar.IsEnabled, "The sidebar is disabled until the project is loaded.");

		gate.SetResult();

		await WaitForStartAsync(session);

		Assert.AreSame(session.CurrentPage, _parts.Shell.MainContent);
		Assert.IsTrue(_parts.Sidebar.IsEnabled);
	}

	[TestMethod]
	public async Task TheStepsThatWaitAreNotMarked()
	{
		TaskCompletionSource gate = new();

		_parts.Preparation.Gate = gate;

		ProjectSessionViewModel session = await _parts.OpenAsync("Sunken Archive", EngineIds.Trng);

		Assert.IsTrue(session.Loading.Steps.Single(static step => step.Id == "studio").IsPending, "The studio step waits for the files.");
		Assert.IsTrue(session.Loading.Steps.Single(static step => step.Id == "launcher").IsDone);
		Assert.IsTrue(session.Loading.Progress is > 0.0 and < 100.0);

		gate.SetResult();

		await WaitForStartAsync(session);
	}

	[TestMethod]
	public async Task AConvertedProjectFileGivesANoticeForThePagesAndAMessageInTheStatusBar()
	{
		ProjectSessionViewModel session = await _parts.OpenAsync("Sunken Archive", EngineIds.Trng);

		await WaitForStartAsync(session);

		// The fixtures are projects of the XML format of the older releases, so opening one converts it.
		ConversionNoticeViewModel? notice = session.Notice;

		Assert.IsNotNull(session.Session.Migration?.BackupFilePath);
		Assert.IsNotNull(notice);
		Assert.IsFalse(notice.IsDismissed, "The notice stays until the user dismisses it.");
		StringAssert.Contains(notice.Body, Path.GetFileName(session.Session.Migration.BackupFilePath));
		StringAssert.Contains(_parts.StatusBar.Message, "TombIDE.Shell.Loading.Converted.Status");
		Assert.IsTrue(session.Loading.Steps.Any(static step => step.Id == "convert"), "The conversion is a step of the loading surface; the notice is not part of it.");
		Assert.AreEqual(0, _parts.Prompts.Information.Count, "Nothing has to be confirmed before the project opens: the original is kept.");

		notice.ShowBackupCommand.Execute(null);

		Assert.AreEqual(session.Session.Migration.BackupFilePath, _parts.Starter.Revealed.Single(), "The backup is shown in the explorer, selected.");
		Assert.IsFalse(notice.IsDismissed, "Showing the backup does not dismiss the notice.");
	}

	[TestMethod]
	public async Task ADismissedNoticeStaysDismissedAndAReopenedProjectHasNone()
	{
		ProjectSessionViewModel session = await _parts.OpenAsync("Sunken Archive", EngineIds.Trng);

		await WaitForStartAsync(session);

		ConversionNoticeViewModel notice = session.Notice ?? throw new AssertFailedException("No notice.");

		session.NavigateTo(ShellPageIds.Utilities);
		session.NavigateTo(ShellPageIds.Levels);

		Assert.IsFalse(notice.IsDismissed, "Moving between pages does not dismiss it.");

		notice.DismissCommand.Execute(null);

		Assert.IsTrue(notice.IsDismissed);
		Assert.AreSame(notice, session.Notice, "The session keeps the notice object; the views hide it.");

		string file = session.ProjectFile;

		Assert.IsTrue(await _parts.Shell.CloseSessionAsync(session));

		ShellOpenOutcome reopened = await _parts.Shell.OpenProjectAsync(file);

		Assert.IsTrue(reopened.IsOpen);

		ProjectSessionViewModel second = reopened.Session ?? throw new AssertFailedException("No session.");

		await WaitForStartAsync(second);

		Assert.IsNull(second.Notice, "The file is converted already, so the same conversion is never announced again.");
		Assert.IsFalse(second.Loading.Steps.Any(static step => step.Id == "convert"));
	}

	[TestMethod]
	public async Task ALauncherThatWasUpdatedIsReportedToTheStatusBarAndTheStepSaysSo()
	{
		_parts.LauncherUpdates.Result = new LauncherUpdateResult(LauncherUpdateStatus.Updated);

		ProjectSessionViewModel session = await _parts.OpenAsync("Sunken Archive", EngineIds.Trng);

		await WaitForStartAsync(session);

		StartupStepViewModel step = session.Loading.Steps.Single(static step => step.Id == "launcher");

		Assert.AreEqual("TombIDE.Shell.Loading.Launcher.Updated", step.Detail);
		Assert.IsTrue(step.HasDetail);
		StringAssert.Contains(_parts.StatusBar.Message, "TombIDE.Shell.Loading");
	}

	[TestMethod]
	public async Task ALauncherThatCannotBeUpdatedDoesNotStopTheProjectFromOpening()
	{
		_parts.LauncherUpdates.Result = new LauncherUpdateResult(LauncherUpdateStatus.Failed, new IOException("in use"));

		ProjectSessionViewModel session = await _parts.OpenAsync("Sunken Archive", EngineIds.Trng);

		await WaitForStartAsync(session);

		Assert.IsTrue(session.Loading.Steps.All(static step => step.IsDone));
		Assert.AreEqual(0, _parts.Prompts.Errors.Count, "A report, not an error box.");
	}

	[TestMethod]
	public async Task CancelStopsTheStartClosesTheProjectAndShowsTheStartPage()
	{
		TaskCompletionSource gate = new();

		_parts.Preparation.Gate = gate;

		ProjectSessionViewModel session = await _parts.OpenAsync("Sunken Archive", EngineIds.Trng);
		FakeStudio studio = _parts.Studios.Studios["Sunken Archive"];

		session.Loading.CancelCommand.Execute(null);

		for (int attempt = 0; attempt < 200 && _parts.Shell.Sessions.Count > 0; attempt++)
			await Task.Delay(20);

		gate.SetResult();

		Assert.AreEqual(0, _parts.Shell.Sessions.Count, "The project is closed.");
		Assert.IsTrue(_parts.Shell.IsStartPageShown);
		Assert.IsNull(studio.MountedInto, "The studio is not mounted for a project that was canceled.");
		Assert.IsTrue(session.Startup.IsCanceled);
	}
}
