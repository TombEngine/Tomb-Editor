using CommunityToolkit.Mvvm.Input;
using TombIDE.Core.Updates;
using TombIDE.Presentation.Shell.Updates;

namespace TombIDE.Core.Tests.Shell;

/// <summary>
/// The automatic check for updates: it shows an update in the title bar and never opens a dialog, it stays silent when it finds nothing or fails, it shares its check with the Check for Updates command,
/// and the setting that switches it off is honored.
/// </summary>
[TestClass]
public class AppUpdateMonitorTests
{
	private ShellParts _parts = null!;

	[TestInitialize]
	public void Create()
		=> _parts = new ShellParts();

	[TestCleanup]
	public void Delete()
		=> _parts.Dispose();

	private static AppUpdateCheck Available(string version)
		=> new(AppUpdateState.Available, "2.1.5", version, "stable", null);

	// The shell has been shown: the first wait is running.
	private void StartTheShell()
		=> _parts.Updates.Start();

	// Fires the wait that is running and returns when the code under test is waiting again, which it does after the check of this turn is over.
	private void RunTheNextTurn()
	{
		int turn = _parts.UpdateClock.Created;

		_parts.UpdateClock.Fire(turn - 1);

		Assert.IsTrue(SpinWait.SpinUntil(() => _parts.UpdateClock.Created > turn, TimeSpan.FromSeconds(10)), "The automatic check did not come back to wait for its next turn.");
	}

	private void AssertNoDialogs()
	{
		Assert.AreEqual(0, _parts.Prompts.Errors.Count, "The automatic check shows no error.");
		Assert.AreEqual(0, _parts.Prompts.Information.Count, "The automatic check shows no message.");
		Assert.AreEqual(0, _parts.Prompts.Confirmations.Count, "The automatic check asks nothing.");
	}

	[TestMethod]
	public void AnUpdateThatTheAutomaticCheckFinds_ShowsInTheTitleBarAndAsANotice_WithoutADialog()
	{
		_parts.Updater.Check = Available("2.1.6");

		StartTheShell();

		Assert.AreEqual(0, _parts.Updater.Checks, "The first check waits; the start of the shell is not delayed by it.");
		Assert.IsFalse(_parts.TitleBar.IsUpdateAvailable);

		RunTheNextTurn();

		Assert.IsTrue(_parts.TitleBar.IsUpdateAvailable);
		StringAssert.Contains(_parts.TitleBar.UpdateText, "2.1.6");
		Assert.IsNotNull(_parts.TitleBar.UpdateNotice);
		Assert.AreEqual(2, _parts.TitleBar.UpdateNotice.Actions.Count, "Update Now and Later.");
		AssertNoDialogs();
	}

	[TestMethod]
	[DataRow(AppUpdateState.NotInstalled)]
	[DataRow(AppUpdateState.UpToDate)]
	[DataRow(AppUpdateState.Failed)]
	public void ACheckThatFindsNoUpdate_IsSilent(AppUpdateState state)
	{
		_parts.Updater.Check = new AppUpdateCheck(state, "2.1.5", null, "stable", state is AppUpdateState.Failed ? "offline" : null);

		StartTheShell();
		RunTheNextTurn();

		Assert.AreEqual(1, _parts.Updater.Checks);
		Assert.IsFalse(_parts.TitleBar.IsUpdateAvailable);
		Assert.IsNull(_parts.TitleBar.UpdateNotice);
		AssertNoDialogs();
	}

	[TestMethod]
	public void ACheckThatThrows_IsSilent_AndTheNextTurnTriesAgain()
	{
		_parts.Updater.CheckFailure = new HttpRequestException("offline");

		StartTheShell();
		RunTheNextTurn();

		Assert.IsFalse(_parts.TitleBar.IsUpdateAvailable);
		AssertNoDialogs();

		_parts.Updater.CheckFailure = null;
		_parts.Updater.Check = Available("2.1.6");

		RunTheNextTurn();

		Assert.IsTrue(_parts.TitleBar.IsUpdateAvailable, "A failure does not end the checks.");
		Assert.AreEqual(TimeSpan.FromHours(12.0), _parts.UpdateClock.DueTime);
	}

	[TestMethod]
	public void AFailedCheckKeepsTheUpdateThatWasFound_AndAnUpToDateOneRemovesIt()
	{
		_parts.Updater.Check = Available("2.1.6");

		StartTheShell();
		RunTheNextTurn();

		_parts.Updater.Check = new AppUpdateCheck(AppUpdateState.Failed, "2.1.5", null, "stable", "offline");

		RunTheNextTurn();

		Assert.IsTrue(_parts.TitleBar.IsUpdateAvailable, "The feed may only be out of reach now.");

		_parts.Updater.Check = new AppUpdateCheck(AppUpdateState.UpToDate, "2.1.6", null, "stable", null);

		RunTheNextTurn();

		Assert.IsFalse(_parts.TitleBar.IsUpdateAvailable);
		Assert.IsNull(_parts.TitleBar.UpdateNotice);
	}

	[TestMethod]
	public async Task WithTheSettingOff_NoCheckRuns_UntilItIsSwitchedOnAgain_AndTheCommandAlwaysWorks()
	{
		_parts.Updater.Check = Available("2.1.6");

		_ = await _parts.Settings.UpdateAsync(static current => current with { CheckForUpdatesAutomatically = false });

		StartTheShell();
		RunTheNextTurn();

		Assert.AreEqual(0, _parts.Updater.Checks);
		Assert.IsFalse(_parts.TitleBar.IsUpdateAvailable);

		await ((IAsyncRelayCommand)_parts.TitleBar.CheckForUpdatesCommand).ExecuteAsync(null);

		Assert.AreEqual(1, _parts.Updater.Checks, "Check for Updates works with the setting off.");

		_ = await _parts.Settings.UpdateAsync(static current => current with { CheckForUpdatesAutomatically = true });

		RunTheNextTurn();

		Assert.AreEqual(2, _parts.Updater.Checks, "The setting is read at each turn, so switching it on needs no restart.");
	}

	[TestMethod]
	public async Task TheCommandJoinsTheCheckThatIsRunning_SoTwoChecksNeverRunAtOnce()
	{
		_parts.Updater.PendingCheck = new TaskCompletionSource<AppUpdateCheck>(TaskCreationOptions.RunContinuationsAsynchronously);

		StartTheShell();
		_parts.UpdateClock.Fire(0);

		Assert.IsTrue(SpinWait.SpinUntil(() => _parts.Updater.Checks == 1, TimeSpan.FromSeconds(10)));

		Task manual = ((IAsyncRelayCommand)_parts.TitleBar.CheckForUpdatesCommand).ExecuteAsync(null);

		Assert.AreEqual(1, _parts.Updater.Checks, "The command waits for the check that runs.");

		_parts.Updater.PendingCheck.SetResult(new AppUpdateCheck(AppUpdateState.UpToDate, "2.1.5", null, "stable", null));

		await manual;

		Assert.AreEqual(1, _parts.Updater.Checks);
		StringAssert.Contains(_parts.Prompts.Information.Single(), "UpdateUpToDate");
	}

	[TestMethod]
	public void Later_HidesTheNoticeForTheVersion_AndTheTitleBarKeepsItsButton()
	{
		_parts.Updater.Check = Available("2.1.6");

		StartTheShell();
		RunTheNextTurn();

		UpdateNoticeViewModel notice = _parts.TitleBar.UpdateNotice!;

		notice.Actions[1].Command.Execute(null);

		Assert.IsTrue(notice.IsDismissed);
		Assert.IsTrue(_parts.TitleBar.IsUpdateAvailable);

		RunTheNextTurn();

		Assert.AreSame(notice, _parts.TitleBar.UpdateNotice, "The same version found again is not offered again.");
		Assert.IsTrue(notice.IsDismissed);

		_parts.Updater.Check = Available("2.1.7");

		RunTheNextTurn();

		Assert.AreNotSame(notice, _parts.TitleBar.UpdateNotice);
		Assert.IsFalse(_parts.TitleBar.UpdateNotice!.IsDismissed, "A newer version is a new offer.");
	}

	[TestMethod]
	public void UpdateNowOfTheNotice_InstallsWithoutAskingAgain()
	{
		_parts.Updater.Check = Available("2.1.6");

		StartTheShell();
		RunTheNextTurn();

		_parts.TitleBar.UpdateNotice!.Actions[0].Command.Execute(null);

		Assert.AreEqual(0, _parts.Prompts.Confirmations.Count, "The button says what it does; the question is not asked a second time.");
		Assert.AreEqual(1, _parts.Updater.Downloaded);
		Assert.AreEqual(1, _parts.Updater.Applied);
		Assert.AreEqual(1, _parts.Host.Exits);
	}
}
