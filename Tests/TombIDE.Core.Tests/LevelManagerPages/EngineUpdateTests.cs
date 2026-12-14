using CommunityToolkit.Mvvm.Messaging;
using TombIDE.Core.EnginePackages;
using TombIDE.Core.EngineUpdate;
using TombIDE.Core.Engines;
using TombIDE.Core.Projects;
using TombIDE.Core.Tests.Shell;
using TombIDE.Fixtures;
using TombIDE.Presentation.EngineUpdate;
using TombIDE.Presentation.LevelManager;
using TombIDE.Presentation.Shell;
using TombIDE.Presentation.Shell.Commands;
using TombIDE.Presentation.Shell.Notices;
using TombIDE.Presentation.Shell.Pages;
using EngineIds = TombIDE.Fixtures.EngineIds;

namespace TombIDE.Core.Tests.LevelManagerPages;

/// <summary>
/// The engine item of the status bar, the notice of the Level Manager and the Update Engine page (plan step 6.6, design V09 and V19): the seven states of the engine, the page in its four states, the
/// checks that must pass, the progress and Cancel until the files are replaced, Done with Re-build All Levels, Failed with Try Again, and the commands of the registry. The update service is a fake
/// that reports what the test scripts; the real one is tested on generated files.
/// </summary>
[TestClass]
public class EngineUpdateTests
{
	private ShellParts _parts = null!;

	[TestInitialize]
	public void Create()
		=> _parts = new ShellParts(static self => self.StandardPages());

	[TestCleanup]
	public void Delete()
		=> _parts.Dispose();

	private static EngineUpdateStatus Available(Project project, string installed = "1.9.1.0", string latest = "2.0.2.0")
		=> new(project.Engine, Version.Parse(installed), Version.Parse(latest), EngineUpdateState.Available, BlockReason: null, Package(project), ["Engine/Bin/", "Engine/Shaders/"]);

	private static EngineUpdateStatus WithState(Project project, EngineUpdateState state, string installed = "2.0.2.0", string latest = "2.0.2.0", UpdateBlockReason? reason = null)
		=> new(project.Engine, Version.Parse(installed), Version.Parse(latest), state, reason, Package(project), []);

	private static EnginePackage Package(Project project)
		=> new() { Engine = project.Engine.Id, Version = new Version(2, 0, 2, 0), FilePath = "TEN.zip", SourceName = "Bundled", SizeBytes = 7 * 1048576 };

	private async Task<(ProjectSessionViewModel Session, LevelManagerPageViewModel Page, SessionEngineStatus Engine)> OpenAsync(string engineId = EngineIds.Ten)
	{
		ProjectSessionViewModel session = await _parts.OpenAsync("Verdant Temple", engineId);
		var page = (LevelManagerPageViewModel)session.CurrentPage!;

		await page.Loaded;

		SessionEngineStatus engine = _parts.EngineStatus.For(session);

		await engine.RefreshAsync();

		return (session, page, engine);
	}

	private async Task<UpdateEnginePageViewModel> OpenUpdatePageAsync(ProjectSessionViewModel session)
	{
		Assert.IsTrue(session.NavigateTo(ShellPageIds.UpdateEngine));

		var update = session.CurrentPageAs<UpdateEnginePageViewModel>();

		await update.Loaded;

		return update;
	}

	[TestMethod]
	public async Task AStateThatWasReadAMomentAgoIsNotReadAgainByThePlacesThatDoNotForceIt()
	{
		(_, _, SessionEngineStatus engine) = await OpenAsync();

		int reads = _parts.EngineUpdates.StatusReads;

		await engine.RefreshAsync(force: false);

		Assert.AreEqual(reads, _parts.EngineUpdates.StatusReads, "The package is not opened again whenever a project comes to the front.");

		await engine.RefreshAsync();

		Assert.AreEqual(reads + 1, _parts.EngineUpdates.StatusReads, "The page and the end of an update always read.");
	}

	[TestMethod]
	public async Task AnEngineThatIsUpToDateShowsLatestInTheStatusBarAndNoNotice()
	{
		_parts.EngineUpdates.Status = project => WithState(project, EngineUpdateState.UpToDate);

		(_, LevelManagerPageViewModel page, SessionEngineStatus engine) = await OpenAsync();

		Assert.AreEqual(EngineStatusKind.Latest, engine.Kind);
		Assert.AreEqual("TombIDE.Shell.EngineUpdate.Item.Latest", _parts.StatusBar.EngineStateText);
		Assert.AreEqual("Misc/tick", _parts.StatusBar.EngineStateIconKey);
		Assert.IsFalse(_parts.StatusBar.IsEngineStateWarning);
		Assert.IsNull(page.EngineNotice, "The status bar item is enough.");
		Assert.IsTrue(_parts.StatusBar.EngineCommand.CanExecute(null));
	}

	[TestMethod]
	public async Task AnOutdatedEngineShowsTheWarningItemAndANoticeWithTheUpdateButton()
	{
		_parts.EngineUpdates.Status = project => Available(project);

		(ProjectSessionViewModel session, LevelManagerPageViewModel page, SessionEngineStatus engine) = await OpenAsync();

		Assert.AreEqual(EngineStatusKind.UpdateAvailable, engine.Kind);
		Assert.AreEqual("TombIDE.Shell.EngineUpdate.Item.Available", _parts.StatusBar.EngineStateText);
		Assert.IsTrue(_parts.StatusBar.IsEngineStateWarning);
		StringAssert.Contains(_parts.StatusBar.EngineText, "Tomb Engine");

		EngineNoticeViewModel notice = page.EngineNotice ?? throw new AssertFailedException("The outdated engine has a notice.");

		Assert.AreEqual(NoticeSeverity.Warning, notice.Severity);
		Assert.AreEqual("TombIDE.Shell.EngineUpdate.Notice.Available(Tomb Engine|1.9.1.0|2.0.2.0)", notice.Message);
		Assert.AreEqual(2, notice.Actions.Count, "Update Engine... and Don't Show Again.");
		Assert.IsTrue(notice.Actions[0].Command.CanExecute(null));

		notice.Actions[0].Command.Execute(null);

		Assert.IsInstanceOfType(session.CurrentPage, typeof(UpdateEnginePageViewModel), "The button opens Update Engine.");
	}

	[TestMethod]
	public async Task ARunningGameBlocksTheUpdateAndTheNoticeSaysWhyWithItsButtonDisabled()
	{
		_parts.EngineUpdates.Status = project => Available(project);
		_parts.EngineUpdates.Blockers.Add(new UpdateBlocker(UpdateBlockerKind.GameRunning, "TombEngine.exe"));

		(_, LevelManagerPageViewModel page, _) = await OpenAsync();

		EngineNoticeViewModel notice = page.EngineNotice!;

		Assert.IsFalse(notice.Actions[0].Command.CanExecute(null));
		StringAssert.EndsWith(notice.Message, "TombIDE.Shell.EngineUpdate.BlockerShort.GameRunning");
	}

	[TestMethod]
	public async Task AVersionThatIsTooOldHasANoticeWithoutAnAction()
	{
		_parts.EngineUpdates.Status = project => WithState(project, EngineUpdateState.Blocked, installed: "1.0.0.0", reason: UpdateBlockReason.VersionTooOld);

		(_, LevelManagerPageViewModel page, SessionEngineStatus engine) = await OpenAsync();

		Assert.AreEqual(EngineStatusKind.ManualUpdate, engine.Kind);
		Assert.AreEqual("TombIDE.Shell.EngineUpdate.Item.Outdated", _parts.StatusBar.EngineStateText);
		Assert.AreEqual("TombIDE.Shell.EngineUpdate.Notice.Manual.VersionTooOld(Tomb Engine|1.0.0.0)", page.EngineNotice?.Message);
		Assert.AreEqual(0, page.EngineNotice!.Actions.Count);
	}

	[TestMethod]
	public async Task AnEngineNewerThanThisTombIdeSaysSoAndOffersTheReleasesPage()
	{
		_parts.EngineUpdates.Status = project => WithState(project, EngineUpdateState.NewerThanPackage, installed: "2.1.0.0");

		(_, LevelManagerPageViewModel page, _) = await OpenAsync();

		Assert.AreEqual("TombIDE.Shell.EngineUpdate.Item.Newer", _parts.StatusBar.EngineStateText);
		Assert.AreEqual("TombIDE.Shell.EngineUpdate.Notice.Newer(2.1.0.0)", page.EngineNotice?.Message);

		page.EngineNotice!.Actions[0].Command.Execute(null);

		CollectionAssert.AreEqual(new[] { ShellLinks.Releases }, _parts.Starter.Addresses);
	}

	[TestMethod]
	public async Task AnEngineWithoutAnUpdateServiceShowsItsNameAndNothingElse()
	{
		(_, LevelManagerPageViewModel page, SessionEngineStatus engine) = await OpenAsync(EngineIds.Trle);

		Assert.AreEqual(EngineStatusKind.NotChecked, engine.Kind);
		Assert.AreEqual(string.Empty, _parts.StatusBar.EngineStateText);
		Assert.IsFalse(_parts.StatusBar.HasEngineState);
		Assert.IsNull(page.EngineNotice);
		Assert.IsFalse(_parts.StatusBar.EngineCommand.CanExecute(null), "TRLE has no update page.");
		Assert.AreEqual("TombIDE.Shell.EngineUpdate.Item.TooltipNone", _parts.StatusBar.EngineTooltip);
	}

	[TestMethod]
	public async Task AProjectWithALegacyStructureGetsTheNonBlockingNoteWithItsExplanation()
	{
		string file = _parts.Workspace.CreateProject(EngineIds.Trle, new FixtureOptions { LegacyStructure = true }, "Old Layout").TrprojPath;
		ShellOpenOutcome outcome = await _parts.Shell.OpenProjectAsync(file);
		ProjectSessionViewModel session = outcome.Session ?? throw new AssertFailedException("The project did not open.");
		var page = (LevelManagerPageViewModel)session.CurrentPage!;

		await page.Loaded;

		EngineNoticeViewModel note = page.LegacyNotice ?? throw new AssertFailedException("A legacy project has the note.");

		Assert.AreEqual(NoticeSeverity.Information, note.Severity);
		Assert.AreEqual(0, note.Actions.Count);
		Assert.IsNotNull(note.Link);

		note.Link.Command.Execute(null);

		await Task.Delay(50);

		Assert.AreEqual("TombIDE.Shell.EngineUpdate.Notice.LegacyExplain", _parts.Prompts.Information.Single());
	}

	[TestMethod]
	public async Task ThePageOffersTheUpdateWithItsSectionsAndChecks()
	{
		_parts.EngineUpdates.Status = project => Available(project);

		(ProjectSessionViewModel session, _, _) = await OpenAsync();
		UpdateEnginePageViewModel update = await OpenUpdatePageAsync(session);

		Assert.AreEqual(UpdatePageState.Available, update.State);
		Assert.AreEqual("TombIDE.Shell.EngineUpdate.Page.Available(Tomb Engine|2.0.2.0)", update.Headline);
		Assert.AreEqual("TombIDE.Shell.EngineUpdate.Replaced.Text(Engine/Bin/, Engine/Shaders/)", update.ReplacedText);
		Assert.AreEqual("TombIDE.Shell.EngineUpdate.Page.Package(Bundled) (7 MB)", update.PackageText);
		Assert.AreEqual(4, update.Checks.Count);
		Assert.IsTrue(update.Checks.All(static check => check.IsPassed));
		Assert.AreEqual("TombIDE.Shell.EngineUpdate.Check.Build", update.Checks[3].Text);
		Assert.IsFalse(update.IsBlocked);
		Assert.IsTrue(update.UpdateCommand.CanExecute(null));
		Assert.AreEqual("TombIDE.Shell.EngineUpdate.Footer.Update", update.UpdateText);
		Assert.AreEqual("TombIDE.Shell.EngineUpdate.Title", update.Heading.Crumbs[1]);
	}

	[TestMethod]
	public async Task AFailedCheckDisablesTheUpdateUntilTheUserChecksAgain()
	{
		_parts.EngineUpdates.Status = project => Available(project);
		_parts.EngineUpdates.Blockers.Add(new UpdateBlocker(UpdateBlockerKind.GameRunning, "TombEngine.exe"));

		(ProjectSessionViewModel session, _, _) = await OpenAsync();
		UpdateEnginePageViewModel update = await OpenUpdatePageAsync(session);

		Assert.IsTrue(update.IsBlocked);
		Assert.IsFalse(update.UpdateCommand.CanExecute(null));
		Assert.IsFalse(update.Checks[1].IsPassed);
		Assert.AreEqual("TombIDE.Shell.EngineUpdate.Blocker.GameRunning(TombEngine.exe)", update.Checks[1].Text);
		Assert.AreEqual("TombIDE.Shell.EngineUpdate.Footer.Blocked", update.FooterHint);

		_parts.EngineUpdates.Blockers.Clear();

		await update.CheckAgainCommand.ExecuteAsync(null);

		Assert.IsFalse(update.IsBlocked);
		Assert.IsTrue(update.UpdateCommand.CanExecute(null));
		Assert.IsTrue(update.Checks.All(static check => check.IsPassed));
	}

	[TestMethod]
	public async Task UpdatingShowsTheProgressThenDoneWithTheBackupAndTheNextStep()
	{
		_parts.EngineUpdates.Status = project => Available(project);

		(ProjectSessionViewModel session, _, SessionEngineStatus engine) = await OpenAsync();
		UpdateEnginePageViewModel update = await OpenUpdatePageAsync(session);

		await update.UpdateCommand.ExecuteAsync(null);

		Assert.AreEqual("Verdant Temple", _parts.EngineUpdates.Updates.Single());
		Assert.AreEqual(UpdatePageState.Done, update.State);
		Assert.AreEqual("TombIDE.Shell.EngineUpdate.Done.Headline(Tomb Engine|2.0.2.0)", update.Headline);
		StringAssert.StartsWith(update.DetailText, "TombIDE.Shell.EngineUpdate.Done.Backup(");
		StringAssert.EndsWith(update.DetailText, "TombIDE.Shell.EngineUpdate.Done.Rebuild");
		Assert.IsTrue(update.ShowBackupCommand.CanExecute(null));
		Assert.AreEqual("TombIDE.Shell.EngineUpdate.Status.Updated(Tomb Engine|2.0.2.0)", _parts.StatusBar.Message);
		Assert.IsFalse(_parts.StatusBar.HasProgress, "The mini bar goes when the update is done.");
		Assert.IsFalse(update.IsBusy);

		update.ShowBackupCommand.Execute(null);

		Assert.AreEqual(1, _parts.Starter.Folders.Count);
		Assert.IsNotNull(engine.Status);
	}

	[TestMethod]
	public async Task WhileTheUpdateRunsBackIsOffAndCancelWorksOnlyUntilTheFilesAreReplaced()
	{
		_parts.EngineUpdates.Status = project => Available(project);
		_parts.EngineUpdates.Gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

		(ProjectSessionViewModel session, _, _) = await OpenAsync();
		UpdateEnginePageViewModel update = await OpenUpdatePageAsync(session);

		Task running = update.UpdateCommand.ExecuteAsync(null);

		Assert.AreEqual(UpdatePageState.Working, update.State);
		Assert.IsTrue(update.IsBusy);
		Assert.IsFalse(update.Heading.BackCommand.CanExecute(null), "Back is disabled while the page works.");
		Assert.IsTrue(update.CanCancelUpdate);
		Assert.IsTrue(_parts.StatusBar.HasProgress);
		Assert.AreEqual("TombIDE.Shell.EngineUpdate.Step.Acquiring", update.ProgressText);

		_parts.EngineUpdates.Gate.SetResult();

		await running;

		Assert.AreEqual(UpdatePageState.Done, update.State);
		Assert.IsFalse(update.CanCancelUpdate, "The update was past the point where it can be canceled.");
	}

	[TestMethod]
	public async Task WhileTheUpdateRunsTheProjectStaysOnThePageAndDoesNotClose()
	{
		_parts.EngineUpdates.Status = project => Available(project);
		_parts.EngineUpdates.Gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

		(ProjectSessionViewModel session, _, _) = await OpenAsync();
		UpdateEnginePageViewModel update = await OpenUpdatePageAsync(session);

		Task running = update.UpdateCommand.ExecuteAsync(null);

		// The sidebar, the title bar's Back, the engine item and the Command Center all navigate through the session (phase 6 checkpoint: the page was left, made again on the next visit,
		// and a second update could start over the same engine folder).
		Assert.IsFalse(session.CanLeaveCurrentPage);
		Assert.IsFalse(session.NavigateTo(ShellPageIds.Levels));
		Assert.IsFalse(session.NavigateTo(ShellPageIds.UpdateEngine));
		Assert.IsFalse(session.GoBack());
		Assert.AreSame(update, session.CurrentPage);
		Assert.IsFalse(_parts.Shell.NavigateBackCommand.CanExecute(null));
		Assert.IsFalse(_parts.Shell.RenameProjectCommand.CanExecute(null), "The project folder is not renamed under the update.");

		Assert.IsFalse(await _parts.Shell.CloseSessionAsync(session), "The project does not close in the middle of the files.");
		CollectionAssert.Contains(_parts.Prompts.Information, "TombIDE.Shell.Busy.Message(Verdant Temple|TombIDE.Shell.EngineUpdate.Title)");
		Assert.IsTrue(_parts.Shell.Sessions.Contains(session));

		_parts.EngineUpdates.Gate.SetResult();

		await running;

		Assert.IsTrue(session.CanLeaveCurrentPage);
		Assert.IsTrue(_parts.Shell.NavigateBackCommand.CanExecute(null));
		Assert.IsTrue(session.NavigateTo(ShellPageIds.Levels));
	}

	[TestMethod]
	public async Task ABuildOfTheLevelsBlocksTheUpdate()
	{
		_parts.EngineUpdates.Status = project => Available(project);
		_parts.Builder.Gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

		(ProjectSessionViewModel session, LevelManagerPageViewModel page, _) = await OpenAsync();

		await page.RebuildAllLevelsCommand.ExecuteAsync(null);

		UpdateEnginePageViewModel update = await OpenUpdatePageAsync(session);

		// Tomb Editor writes into the engine folder while it builds (phase 6 checkpoint).
		Assert.IsTrue(update.IsBlocked);
		Assert.IsFalse(update.UpdateCommand.CanExecute(null));
		Assert.AreEqual("TombIDE.Shell.EngineUpdate.Check.BuildRunning", update.Checks[3].Text);
		Assert.IsFalse(update.Checks[3].IsPassed);

		_parts.Builder.Gate.SetResult();

		await page.Build.WhenIdleAsync();
		await update.CheckAgainCommand.ExecuteAsync(null);

		Assert.IsFalse(update.IsBlocked);
		Assert.IsTrue(update.UpdateCommand.CanExecute(null));
	}

	[TestMethod]
	public async Task ABuildThatEndsWhileThePageIsOpenClearsTheBlockerAndEnablesTheUpdate()
	{
		_parts.EngineUpdates.Status = project => Available(project);
		_parts.Builder.Gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

		(ProjectSessionViewModel session, LevelManagerPageViewModel page, _) = await OpenAsync();

		await page.RebuildAllLevelsCommand.ExecuteAsync(null);

		UpdateEnginePageViewModel update = await OpenUpdatePageAsync(session);

		Assert.IsTrue(update.IsBlocked, "A build that was running when the page was made blocks it.");

		_parts.Builder.Gate.SetResult();

		await page.Build.WhenIdleAsync();

		// Nobody asks the page to check again: the end of the build reaches it through the messenger.
		Assert.IsFalse(update.IsBlocked);
		Assert.IsTrue(update.UpdateCommand.CanExecute(null));
		Assert.IsTrue(update.Checks[3].IsPassed);
		Assert.AreEqual("TombIDE.Shell.EngineUpdate.Check.Build", update.Checks[3].Text);
	}

	[TestMethod]
	public async Task ABuildThatStartsWhileThePageIsOpenBlocksTheUpdate()
	{
		_parts.EngineUpdates.Status = project => Available(project);
		_parts.Builder.Gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

		(ProjectSessionViewModel session, LevelManagerPageViewModel page, _) = await OpenAsync();
		UpdateEnginePageViewModel update = await OpenUpdatePageAsync(session);

		Assert.IsFalse(update.IsBlocked);

		_ = page.Build.RebuildAllAsync();

		Assert.IsTrue(page.Build.IsBuilding);
		Assert.IsTrue(update.IsBlocked);
		Assert.IsFalse(update.UpdateCommand.CanExecute(null));

		_parts.Builder.Gate.SetResult();

		await page.Build.WhenIdleAsync();

		Assert.IsFalse(update.IsBlocked);
	}

	[TestMethod]
	public async Task TheBuildOfAnotherProjectDoesNotBlockThePage()
	{
		_parts.EngineUpdates.Status = project => Available(project);

		(ProjectSessionViewModel session, _, _) = await OpenAsync();
		ProjectSessionViewModel other = await _parts.OpenAsync("Sunken Archive", EngineIds.Ten);

		Assert.IsTrue(session.NavigateTo(ShellPageIds.UpdateEngine));

		var update = session.CurrentPageAs<UpdateEnginePageViewModel>();

		await update.Loaded;

		_ = _parts.Messenger.Send(new BuildStateChangedMessage(other.Session, IsBuilding: true));

		Assert.IsFalse(update.IsBlocked, "The message names another session.");

		_ = _parts.Messenger.Send(new BuildStateChangedMessage(session.Session, IsBuilding: true));

		Assert.IsTrue(update.IsBlocked);
	}

	[TestMethod]
	public async Task APageThatWasLeftHearsNoMoreOfTheBuild_AndTheNextVisitMakesAPageThatDoes()
	{
		_parts.EngineUpdates.Status = project => Available(project);

		(ProjectSessionViewModel session, LevelManagerPageViewModel levels, _) = await OpenAsync();
		UpdateEnginePageViewModel update = await OpenUpdatePageAsync(session);

		Assert.IsTrue(_parts.Messenger.IsRegistered<BuildStateChangedMessage>(update));

		Assert.IsTrue(session.NavigateTo(ShellPageIds.Levels));

		Assert.IsFalse(_parts.Messenger.IsRegistered<BuildStateChangedMessage>(update), "The page was not kept, so the session lets go of it when it moves away.");

		// A build runs while the page is away; the next visit makes a new page, which asks for the state that it missed and then follows the build.
		_parts.Builder.Gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

		await levels.RebuildAllLevelsCommand.ExecuteAsync(null);

		UpdateEnginePageViewModel again = await OpenUpdatePageAsync(session);

		Assert.AreNotSame(update, again);
		Assert.IsTrue(_parts.Messenger.IsRegistered<BuildStateChangedMessage>(again));
		Assert.IsFalse(_parts.Messenger.IsRegistered<BuildStateChangedMessage>(update));
		Assert.IsTrue(again.IsBlocked);

		_parts.Builder.Gate.SetResult();

		await levels.Build.WhenIdleAsync();

		Assert.IsFalse(again.IsBlocked);
	}

	[TestMethod]
	public async Task ThePageAsksOnlyTheBuildOutputOfItsOwnProject()
	{
		_parts.EngineUpdates.Status = project => Available(project);

		(ProjectSessionViewModel first, LevelManagerPageViewModel firstLevels, _) = await OpenAsync();
		ProjectSessionViewModel second = await _parts.OpenAsync("Sunken Archive", EngineIds.Ten);
		var secondLevels = second.PageOf<LevelManagerPageViewModel>(ShellPageIds.Levels);

		await secondLevels.Loaded;

		// The later project builds and the earlier one is idle: the idle build output answers a request first, if it answers for a project that it does not belong to, with its false.
		_parts.Builder.Gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

		await secondLevels.RebuildAllLevelsCommand.ExecuteAsync(null);

		UpdateEnginePageViewModel building = await OpenUpdatePageAsync(second);

		Assert.IsTrue(building.IsBlocked, "The build of this project blocks the page, whatever the idle output of the other project says.");

		UpdateEnginePageViewModel idle = await OpenUpdatePageAsync(first);

		Assert.IsFalse(idle.IsBlocked, "The build of the other project is none of this page.");

		_parts.Builder.Gate.SetResult();

		await secondLevels.Build.WhenIdleAsync();

		// The other way round: the earlier project builds, and the later one is idle and must not be blocked by the answer of the output of the other.
		_parts.Builder.Gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

		await firstLevels.RebuildAllLevelsCommand.ExecuteAsync(null);

		Assert.IsTrue(second.NavigateTo(ShellPageIds.Levels));

		UpdateEnginePageViewModel other = await OpenUpdatePageAsync(second);

		Assert.IsFalse(other.IsBlocked);

		_parts.Builder.Gate.SetResult();

		await firstLevels.Build.WhenIdleAsync();
	}

	[TestMethod]
	public async Task ThePageThatIsInFrontWhenTheSessionEndsLetsGoOfTheMessenger()
	{
		_parts.EngineUpdates.Status = project => Available(project);

		(ProjectSessionViewModel session, LevelManagerPageViewModel levels, _) = await OpenAsync();
		UpdateEnginePageViewModel update = await OpenUpdatePageAsync(session);

		Assert.IsTrue(await _parts.Shell.CloseSessionAsync(session));

		Assert.IsFalse(_parts.Messenger.IsRegistered<BuildStateChangedMessage>(update));
		Assert.IsFalse(_parts.Messenger.IsRegistered<BuildRunningRequest>(levels.Build));
	}

	[TestMethod]
	public async Task CancelStopsTheUpdateAndOffersItAgain()
	{
		_parts.EngineUpdates.Status = project => Available(project);
		_parts.EngineUpdates.Gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

		(ProjectSessionViewModel session, _, _) = await OpenAsync();
		UpdateEnginePageViewModel update = await OpenUpdatePageAsync(session);

		Task running = update.UpdateCommand.ExecuteAsync(null);

		update.CancelCommand.Execute(null);

		await running;

		Assert.AreEqual(UpdatePageState.Available, update.State);
		Assert.AreEqual("TombIDE.Shell.EngineUpdate.Status.Canceled", update.SummaryText);
		Assert.IsFalse(update.IsBusy);
		Assert.IsTrue(update.UpdateCommand.CanExecute(null));
	}

	[TestMethod]
	public async Task AFailedUpdateSaysThatThePreviousFilesAreBackAndTryAgainReadsTheStateAgain()
	{
		_parts.EngineUpdates.Status = project => Available(project);
		_parts.EngineUpdates.Failure = new EngineUpdateException(EngineUpdateProblem.ReplacingFailed, "locked") { IsRestored = true, BackupFolder = "backup" };

		(ProjectSessionViewModel session, _, _) = await OpenAsync();
		UpdateEnginePageViewModel update = await OpenUpdatePageAsync(session);

		await update.UpdateCommand.ExecuteAsync(null);

		Assert.AreEqual(UpdatePageState.Failed, update.State);
		Assert.AreEqual("TombIDE.Shell.EngineUpdate.Failed.Headline", update.Headline);
		Assert.AreEqual("TombIDE.Shell.EngineUpdate.Failed.Restored", update.DetailText);
		StringAssert.StartsWith(update.ResultText, "TombIDE.Shell.EngineUpdate.Failed.Problem.ReplacingFailed(");
		Assert.AreEqual("TombIDE.Shell.EngineUpdate.Status.Failed(Tomb Engine)", _parts.StatusBar.Message);

		_parts.EngineUpdates.Failure = null;

		await update.TryAgainCommand.ExecuteAsync(null);

		Assert.AreEqual(UpdatePageState.Available, update.State);
	}

	[TestMethod]
	public async Task AnUpdateWhoseFileWasBlockedByAnotherProgram_NamesTheFolderToAllow_AndSaysThatThePreviousFilesAreBack()
	{
		_parts.EngineUpdates.Status = project => Available(project);
		_parts.EngineUpdates.Failure = new EngineUpdateException(EngineUpdateProblem.ReplacingBlocked, "virus") { IsRestored = true, BlockedFolder = @"C:\Games\Verdant Temple\Engine" };

		(ProjectSessionViewModel session, _, _) = await OpenAsync();
		UpdateEnginePageViewModel update = await OpenUpdatePageAsync(session);

		await update.UpdateCommand.ExecuteAsync(null);

		Assert.AreEqual(UpdatePageState.Failed, update.State);
		Assert.AreEqual(@"TombIDE.Shell.EngineUpdate.Failed.Problem.ReplacingBlocked(C:\Games\Verdant Temple\Engine)", update.ResultText);
		Assert.AreEqual("TombIDE.Shell.EngineUpdate.Failed.Restored", update.DetailText);
	}

	[TestMethod]
	public async Task ABlockedStartIsListedWithEveryBlocker()
	{
		_parts.EngineUpdates.Status = project => Available(project);

		(ProjectSessionViewModel session, _, _) = await OpenAsync();
		UpdateEnginePageViewModel update = await OpenUpdatePageAsync(session);

		_parts.EngineUpdates.Failure = new EngineUpdateException(EngineUpdateProblem.Blocked, "blocked") { Blockers = [new UpdateBlocker(UpdateBlockerKind.GameRunning, "TombEngine.exe"), new UpdateBlocker(UpdateBlockerKind.FileLocked, "Engine/Bin/x.dll")] };

		await update.UpdateCommand.ExecuteAsync(null);

		StringAssert.Contains(update.ResultText, "TombIDE.Shell.EngineUpdate.Blocker.GameRunning(TombEngine.exe)");
		StringAssert.Contains(update.ResultText, "TombIDE.Shell.EngineUpdate.Blocker.FileLocked(Engine/Bin/x.dll)");
	}

	[TestMethod]
	public async Task DoneOffersToRebuildEveryLevelWithTheNewEngine()
	{
		_parts.EngineUpdates.Status = project => Available(project);

		(ProjectSessionViewModel session, LevelManagerPageViewModel levels, _) = await OpenAsync();
		UpdateEnginePageViewModel update = await OpenUpdatePageAsync(session);

		await update.UpdateCommand.ExecuteAsync(null);

		update.RebuildAllCommand.Execute(null);

		await levels.Build.WhenIdleAsync();

		Assert.AreSame(levels, session.CurrentPage, "The Level Manager is shown again.");
		Assert.AreEqual(1, _parts.Builder.Requests.Count);
		Assert.AreEqual(3, _parts.Builder.Requests[0].Prj2Files.Count);
	}

	[TestMethod]
	public async Task AnEngineThatIsUpToDateOffersToApplyTheUpdateAgain()
	{
		_parts.EngineUpdates.Status = project => WithState(project, EngineUpdateState.UpToDate);

		(ProjectSessionViewModel session, _, _) = await OpenAsync();
		UpdateEnginePageViewModel update = await OpenUpdatePageAsync(session);

		Assert.AreEqual(UpdatePageState.Reapply, update.State);
		Assert.AreEqual("TombIDE.Shell.EngineUpdate.Footer.Reapply", update.UpdateText);
		Assert.AreEqual("TombIDE.Shell.EngineUpdate.Page.Installed(Tomb Engine|2.0.2.0)", update.Headline);
		Assert.IsTrue(update.UpdateCommand.CanExecute(null));
	}

	[TestMethod]
	public async Task AnEngineWithNoPackageOrNewerThanTheIdeHasNothingToUpdate()
	{
		(ProjectSessionViewModel session, _, _) = await OpenAsync();
		UpdateEnginePageViewModel update = await OpenUpdatePageAsync(session);

		Assert.AreEqual(UpdatePageState.NotUpdatable, update.State);
		Assert.AreEqual("TombIDE.Shell.EngineUpdate.Page.NoPackage(Tomb Engine)", update.Headline);
		Assert.IsFalse(update.UpdateCommand.CanExecute(null));
	}

	[TestMethod]
	public async Task TheCommandsOfTheRegistryOpenTheUpdatePageForAnEngineThatHasOne()
	{
		_parts.EngineUpdates.Status = project => Available(project);

		(ProjectSessionViewModel session, _, _) = await OpenAsync();

		ShellCommand update = _parts.Shell.Commands.Find("levels.updateEngine") ?? throw new AssertFailedException("Update Engine is a command.");
		ShellCommand reapply = _parts.Shell.Commands.Find("levels.reapplyEngineUpdate") ?? throw new AssertFailedException("Reapply Engine Update is a command.");

		Assert.IsTrue(update.Command.CanExecute(null));
		Assert.IsTrue(reapply.Command.CanExecute(null));

		reapply.Command.Execute(null);

		Assert.IsInstanceOfType(session.CurrentPage, typeof(UpdateEnginePageViewModel));

		_ = session.GoBack();

		ProjectSessionViewModel classic = await _parts.OpenAsync("Classic Game", EngineIds.Trle);

		Assert.IsTrue(classic.IsActive);
		Assert.IsFalse(update.Command.CanExecute(null), "An engine that the IDE cannot update has no Update Engine command.");
	}
}
