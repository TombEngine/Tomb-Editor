using TombIDE.Core.Engines;
using TombIDE.Core.LevelManager;
using TombIDE.Core.Projects;
using TombIDE.Core.Recents;
using TombIDE.Core.Sessions;
using TombIDE.Fixtures;
using TombIDE.Presentation.LevelManager;
using TombIDE.Presentation.Shell;
using TombIDE.Presentation.Shell.Pages;
using TombIDE.Presentation.Shell.Studio;
using EngineIds = TombIDE.Fixtures.EngineIds;

namespace TombIDE.Core.Tests.Shell;

/// <summary>
/// The shell: several projects open at once, the one in front, the background projects, closing a session and the Close Projects review.
/// </summary>
[TestClass]
public class ShellViewModelTests
{
	private ShellParts _parts = null!;

	private RecordingPrompts _prompts => _parts.Prompts;

	private FakeDialogService _dialogs => _parts.Dialogs;

	private FakeStudioFactory _studios => _parts.Studios;

	private FakeApplicationHost _host => _parts.Host;

	private FakePreparation _preparation => _parts.Preparation;

	private FixtureWorkspace _workspace => _parts.Workspace;

	private ProjectSessionManager _manager => _parts.Manager;

	private RecentProjectsStore _recents => _parts.Recents;

	private ShellViewModel _shell => _parts.Shell;

	[TestInitialize]
	public void CreateShell()
		=> _parts = new ShellParts();

	[TestCleanup]
	public void DeleteShell()
		=> _parts.Dispose();

	private string CreateProject(string name, string engineId = EngineIds.Trle)
		=> _workspace.CreateProject(engineId, name: name).TrprojPath;

	private async Task<ProjectSessionViewModel> OpenAsync(string name, string engineId = EngineIds.Trle)
	{
		ShellOpenOutcome outcome = await _shell.OpenProjectAsync(CreateProject(name, engineId));

		Assert.IsTrue(outcome.IsOpen, outcome.Status.ToString());

		return outcome.Session ?? throw new AssertFailedException("No session.");
	}

	[TestMethod]
	public void AShellWithNoProjectShowsTheStartPage()
	{
		Assert.IsNull(_shell.ActiveSession);
		Assert.IsTrue(_shell.IsStartPageShown);
		Assert.AreEqual("TombIDE.Shell.Title", _shell.WindowTitle);
		Assert.AreEqual(0, _shell.Sessions.Count);
	}

	[TestMethod]
	public async Task OpeningAProjectBringsItToTheFrontAndNotesItInTheList()
	{
		ProjectSessionViewModel session = await OpenAsync("First Project");

		Assert.AreSame(session, _shell.ActiveSession);
		Assert.IsTrue(session.IsActive);
		Assert.IsFalse(_shell.IsStartPageShown);
		Assert.AreEqual("First Project - TombIDE.Shell.Title", _shell.WindowTitle);
		Assert.AreEqual("First Project - TombIDE.Shell.Title", _shell.TitleBar.Title);

		RecentProject[] recents = [.. await _recents.LoadAsync()];

		Assert.AreEqual(1, recents.Length);
		Assert.AreEqual(session.ProjectFile, recents[0].ProjectFile);
		Assert.IsNotNull(recents[0].LastOpenedUtc);
		Assert.AreEqual(0, _prompts.Information.Count, "The conversion of the project file is a notice on the loading surface and a message in the status bar, not a question.");
	}

	[TestMethod]
	public async Task EverySessionStartsOnTheFirstRegisteredPage()
	{
		ProjectSessionViewModel session = await OpenAsync("Paged Project");

		Assert.IsInstanceOfType(session.CurrentPage, typeof(EmptySessionPageViewModel));
		Assert.AreEqual("Paged Project", session.CurrentPage?.Title);
		Assert.AreEqual(EmptySessionPageFactory.PageId, session.Navigation.Current?.PageId);
		Assert.IsFalse(session.NavigateTo("no such page"));
	}

	[TestMethod]
	public async Task TheProjectsThatAreNotInFrontAreInTheBackground()
	{
		ProjectSessionViewModel first = await OpenAsync("First Project");
		ProjectSessionViewModel second = await OpenAsync("Second Project", EngineIds.Ten);

		Assert.AreSame(second, _shell.ActiveSession);
		CollectionAssert.AreEqual(new[] { first, second }, _shell.Sessions.ToArray());
		CollectionAssert.AreEqual(new[] { first }, _shell.BackgroundSessions.ToArray());
		Assert.IsTrue(first.IsBackground);
		Assert.IsFalse(second.IsBackground);

		_shell.SwitchTo(first);

		Assert.AreSame(first, _shell.ActiveSession);
		CollectionAssert.AreEqual(new[] { second }, _shell.BackgroundSessions.ToArray());
		Assert.IsTrue(second.IsBackground);

		_shell.ShowStartPage();

		Assert.IsTrue(_shell.IsStartPageShown);
		CollectionAssert.AreEqual(new[] { first, second }, _shell.BackgroundSessions.ToArray(), "The start page leaves every project open in the background.");
		Assert.AreEqual(2, _manager.Sessions.Count);
	}

	[TestMethod]
	public async Task SwitchingToASessionThatIsNotOpenIsRefused()
	{
		ProjectSessionViewModel session = await OpenAsync("Closed Project");

		Assert.IsTrue(await _shell.CloseSessionAsync(session));
		Assert.ThrowsException<ArgumentException>(() => _shell.SwitchTo(session));
	}

	[TestMethod]
	public async Task OpeningAnOpenProjectAgainOnlyBringsItToTheFront()
	{
		ProjectSessionViewModel first = await OpenAsync("First Project");
		string firstFile = first.ProjectFile;
		_ = await OpenAsync("Second Project");

		ShellOpenOutcome again = await _shell.OpenProjectAsync(firstFile);

		Assert.AreEqual(ShellOpenStatus.AlreadyOpen, again.Status);
		Assert.AreSame(first, again.Session);
		Assert.AreSame(first, _shell.ActiveSession);
		Assert.AreEqual(2, _shell.Sessions.Count);
	}

	[TestMethod]
	public async Task ClosingTheFrontSessionBringsBackTheOneThatWasInFrontBefore()
	{
		ProjectSessionViewModel first = await OpenAsync("First Project");
		ProjectSessionViewModel second = await OpenAsync("Second Project");
		ProjectSessionViewModel third = await OpenAsync("Third Project");

		_shell.SwitchTo(first);

		Assert.IsTrue(await _shell.CloseSessionAsync(first));

		Assert.AreSame(third, _shell.ActiveSession, "The project in front before the closed one comes back.");
		Assert.IsTrue(await _shell.CloseSessionAsync(third));
		Assert.AreSame(second, _shell.ActiveSession);
		Assert.IsTrue(await _shell.CloseSessionAsync(second));

		Assert.IsNull(_shell.ActiveSession);
		Assert.IsTrue(_shell.IsStartPageShown);
		Assert.AreEqual(0, _manager.Sessions.Count);
	}

	[TestMethod]
	public async Task ClosingABackgroundSessionLeavesTheFrontOneAlone()
	{
		ProjectSessionViewModel first = await OpenAsync("First Project");
		ProjectSessionViewModel second = await OpenAsync("Second Project");

		Assert.IsTrue(await _shell.CloseSessionAsync(first));

		Assert.AreSame(second, _shell.ActiveSession);
		Assert.AreEqual(0, _shell.BackgroundSessions.Count);
	}

	[TestMethod]
	public async Task AStudioThatDoesNotAgreeKeepsTheSessionOpen()
	{
		_studios.Configure = static studio => studio.AgreesToClose = false;

		ProjectSessionViewModel session = await OpenAsync("Unsaved Project");

		Assert.IsFalse(await _shell.CloseSessionAsync(session));

		Assert.AreEqual(1, _shell.Sessions.Count);
		Assert.AreEqual(0, _studios.Studios["Unsaved Project"].Stops);
		Assert.IsFalse(session.Session.IsClosed);
	}

	[TestMethod]
	public async Task AStudioThatFailsToAnswerCountsAsARefusalAndTheUserIsTold()
	{
		_studios.Configure = static studio => studio.ThrowOnClose = new InvalidOperationException("broken");

		ProjectSessionViewModel session = await OpenAsync("Broken Project");

		Assert.IsFalse(await _shell.CloseSessionAsync(session));
		Assert.AreEqual(1, _shell.Sessions.Count);
		Assert.AreEqual(1, _prompts.Errors.Count);
	}

	[TestMethod]
	public async Task ClosingASessionStopsItsStudioOnce()
	{
		ProjectSessionViewModel session = await OpenAsync("Studio Project");
		FakeStudio studio = _studios.Studios["Studio Project"];

		Assert.IsTrue(await _shell.CloseSessionAsync(session));
		Assert.IsTrue(await _shell.CloseSessionAsync(session), "Closing a closed session is harmless.");

		Assert.AreEqual(1, studio.CloseRequests);
		Assert.AreEqual(1, studio.Stops);
		Assert.IsTrue(session.Session.IsClosed);
	}

	[TestMethod]
	public async Task ExitWithOneProjectAndNothingUnsavedAsksNoReview()
	{
		_ = await OpenAsync("Only Project");

		Assert.IsTrue(await _shell.CloseAllAsync());

		Assert.AreEqual(0, _dialogs.Reviews.Count);
		Assert.AreEqual(0, _manager.Sessions.Count);
	}

	[TestMethod]
	public async Task ExitWithSeveralProjectsShowsTheReviewAndClosesThemAll()
	{
		_ = await OpenAsync("First Project");
		_ = await OpenAsync("Second Project");

		Assert.IsTrue(await _shell.CloseAllAsync());

		Assert.AreEqual(1, _dialogs.Reviews.Count);
		CollectionAssert.AreEqual(new[] { "First Project", "Second Project" }, _dialogs.Reviews[0].Items.Select(static item => item.Name).ToArray());
		Assert.AreEqual(0, _manager.Sessions.Count);
		Assert.AreEqual(0, _shell.Sessions.Count);
	}

	[TestMethod]
	public async Task WhileTheIdeEndsNoProjectOpens()
	{
		var work = new TaskCompletionSource();
		ProjectSessionViewModel closed = await OpenAsync("Closed Project");

		_shell.AddEndingWork(() => work.Task);

		Task<bool> end = _shell.CloseAllToEndAsync();

		Assert.AreEqual((true, false), (_shell.IsEnding, end.IsCompleted));

		// The shell tells the reason itself, or leaves it to the caller.
		ShellOpenOutcome told = await _shell.OpenProjectAsync(closed.ProjectFile);
		ShellOpenOutcome silent = await _shell.OpenProjectAsync(closed.ProjectFile, reportProblems: false);
		ShellOpenOutcome moved = await _shell.RelocateProjectAsync(Path.Combine(_workspace.Root, "Gone", "Gone.trproj"), closed.Root);

		Assert.AreEqual((ShellOpenStatus.Ending, ShellOpenStatus.Ending, ShellOpenStatus.Ending), (told.Status, silent.Status, moved.Status));
		CollectionAssert.AreEqual(new[] { "TombIDE.Shell.Open.Ending", "TombIDE.Shell.Open.Ending" }, _prompts.Information);
		Assert.AreEqual("TombIDE.Shell.Open.Ending", _shell.Describe(silent, closed.ProjectFile));

		work.SetResult();

		Assert.IsTrue(await end);
		Assert.AreEqual((0, 0), (_shell.Sessions.Count, _manager.Sessions.Count));
	}

	[TestMethod]
	public async Task AProjectThatIsStillBeingReadWhenTheIdeEndsDoesNotOpen()
	{
		Task<bool>? end = null;

		// The project is read, and the shell does not know it yet.
		_manager.SessionsChanged += (_, e) =>
		{
			if (e.Change == SessionsChange.Opened)
				end = _shell.CloseAllToEndAsync();
		};

		ShellOpenOutcome late = await _shell.OpenProjectAsync(_parts.CreateProject("Late Project"), reportProblems: false);

		Assert.IsTrue(await end!);
		Assert.AreEqual((ShellOpenStatus.Ending, 0, 0), (late.Status, _shell.Sessions.Count, _manager.Sessions.Count));
	}

	[TestMethod]
	[DataRow(true)]
	[DataRow(false)]
	public async Task AProjectThatOpensWhileTheEndAsksIsAskedToo(bool agrees)
	{
		string late = _parts.CreateProject("Late Project");

		_studios.Configure = static studio => studio.HasUnsavedWork = true;
		_ = await OpenAsync("First Project");

		// Another start of the IDE hands over a project file while the question is on the screen.
		_studios.Configure = studio => (studio.HasUnsavedWork, studio.AgreesToClose) = (true, agrees);
		_studios.Studios["First Project"].WhenAsked = () => _ = _shell.OpenProjectAsync(late).GetAwaiter().GetResult();

		Assert.AreEqual(agrees, await _shell.CloseAllToEndAsync());
		Assert.AreEqual((agrees, agrees ? 0 : 1), (_shell.IsEnding, _shell.Sessions.Count));
		CollectionAssert.AreEqual(new[] { "First Project", "Late Project" }, _dialogs.Reviews.Select(static review => review.Items.Single().Name).ToArray());
		Assert.AreEqual((1, agrees ? 1 : 0), (_studios.Studios["Late Project"].CloseRequests, _studios.Studios["Late Project"].Stops));

		if (!agrees)
			_ = await OpenAsync("Third Project");
	}

	[TestMethod]
	public async Task CancelingTheReviewKeepsEveryProjectOpen()
	{
		_dialogs.AcceptReview = false;

		_ = await OpenAsync("First Project");
		_ = await OpenAsync("Second Project");

		Assert.IsFalse(await _shell.CloseAllAsync());

		Assert.AreEqual(2, _manager.Sessions.Count);
	}

	[TestMethod]
	public async Task UnsavedWorkInOneProjectShowsTheReviewEvenForOneProject()
	{
		_studios.Configure = static studio => studio.HasUnsavedWork = true;

		_ = await OpenAsync("Unsaved Project");

		Assert.IsTrue(_shell.HasUnsavedWork());
		Assert.IsTrue(await _shell.CloseAllAsync());

		Assert.AreEqual(1, _dialogs.Reviews.Count);
		Assert.IsTrue(_dialogs.Reviews[0].Items[0].HasUnsavedWork);
		Assert.AreEqual("TombIDE.Shell.CloseProjects.UnsavedNote", _dialogs.Reviews[0].UnsavedNote);
	}

	[TestMethod]
	public async Task TheFirstStudioThatCancelsKeepsTheIdeOpenAndTheProjectsClosedBeforeStayClosed()
	{
		_ = await OpenAsync("Background Project");

		_studios.Configure = static studio => studio.AgreesToClose = false;

		ProjectSessionViewModel front = await OpenAsync("Front Project");

		Assert.IsFalse(await _shell.CloseAllAsync());

		// The background project agreed (its studio was made before the setting), the front one did not: it is the one that is left, and it stays in front.
		CollectionAssert.AreEqual(new[] { front }, _shell.Sessions.ToArray());
		Assert.AreSame(front, _shell.ActiveSession);
	}

	[TestMethod]
	public async Task AProjectWithUnsavedTextComesToTheFrontInTheScriptModeBeforeItsStudioAsks()
	{
		var text = EchoLocalizer.Create();
		using var parts = new ShellParts(self => [new LevelManagerPageFactory(self.LevelServices), new ScriptPageFactory(text)]);

		ProjectSessionViewModel background = await parts.OpenAsync("Background Project");
		ProjectSessionViewModel front = await parts.OpenAsync("Front Project");
		var asked = new List<(ProjectSessionViewModel? Active, string? Page)>();

		parts.Studios.Studios["Background Project"].HasUnsavedWork = true;

		foreach (FakeStudio studio in parts.Studios.Studios.Values)
			studio.WhenAsked = () => asked.Add((parts.Shell.ActiveSession, parts.Shell.ActiveSession?.Navigation.Current?.PageId));

		Assert.IsTrue(await parts.Shell.CloseAllAsync());

		// The studio names a document by its file name only: the user sees the project and the text that the question is about, not the project that was in front.
		Assert.AreEqual((background, ShellPageIds.Script), asked[0]);

		// The project with nothing unsaved asks nothing of its own and is not moved.
		Assert.AreEqual((front, ShellPageIds.Levels), asked[1]);
	}

	[TestMethod]
	public async Task CancelingTheQuestionOfABackgroundProjectLeavesItInFrontWithItsUnsavedText()
	{
		var text = EchoLocalizer.Create();
		using var parts = new ShellParts(self => [new LevelManagerPageFactory(self.LevelServices), new ScriptPageFactory(text)]);

		ProjectSessionViewModel background = await parts.OpenAsync("Background Project");
		_ = await parts.OpenAsync("Front Project");
		FakeStudio studio = parts.Studios.Studios["Background Project"];

		studio.HasUnsavedWork = true;
		studio.AgreesToClose = false;

		Assert.IsFalse(await parts.Shell.CloseSessionAsync(background));

		Assert.AreSame(background, parts.Shell.ActiveSession);
		Assert.AreEqual(ShellPageIds.Script, background.Navigation.Current?.PageId);
		Assert.AreEqual(0, studio.Stops);
		Assert.AreEqual(2, parts.Shell.Sessions.Count);
	}

	[TestMethod]
	public async Task AFileThatIsNotAProjectFileIsRefusedBeforeCoreIsAsked()
	{
		ShellOpenOutcome outcome = await _shell.OpenProjectAsync(Path.Combine(_workspace.Root, "Level.prj2"));

		Assert.AreEqual(ShellOpenStatus.InvalidFileType, outcome.Status);
		Assert.IsNull(outcome.Result);
		Assert.AreEqual("TombIDE.Shell.Open.InvalidFileType", _prompts.Errors.Single());
		Assert.AreEqual(0, _shell.Sessions.Count);
	}

	[TestMethod]
	public async Task AMissingProjectIsExplainedAndOpensNothing()
	{
		ShellOpenOutcome outcome = await _shell.OpenProjectAsync(Path.Combine(_workspace.Root, "Gone", "Game.trproj"));

		Assert.AreEqual(ShellOpenStatus.FileMissing, outcome.Status);
		StringAssert.StartsWith(_prompts.Errors.Single(), "TombIDE.Shell.Open.FileMissing");
		Assert.IsTrue(_shell.IsStartPageShown);
	}

	[TestMethod]
	public async Task TheStartPageCanAskForNoBoxAndShowAMissingProjectItself()
	{
		ShellOpenOutcome outcome = await _shell.OpenProjectAsync(Path.Combine(_workspace.Root, "Gone", "Game.trproj"), reportProblems: false);

		Assert.AreEqual(ShellOpenStatus.FileMissing, outcome.Status);
		Assert.AreEqual(0, _prompts.Errors.Count);
		Assert.IsNotNull(outcome.Result?.NearestExistingFolder);
	}

	[TestMethod]
	public async Task AProjectThatAnotherProcessHasIsExplained()
	{
		string file = CreateProject("Held Project");

		using ProjectLock other = _parts.Locks.TryAcquire(Path.GetDirectoryName(file) ?? string.Empty).Lock ?? throw new AssertFailedException("The lock was not acquired.");

		ShellOpenOutcome outcome = await _shell.OpenProjectAsync(file);

		Assert.AreEqual(ShellOpenStatus.LockedByAnotherProcess, outcome.Status);
		StringAssert.StartsWith(_prompts.Errors.Single(), "TombIDE.Shell.Open.Locked");
		Assert.AreEqual(0, _shell.Sessions.Count);
		Assert.AreEqual(0, (await _recents.LoadAsync()).Count, "A project that did not open is not noted in the list.");
	}

	[TestMethod]
	public async Task AMovedProjectIsOpenedFromTheFolderThatTheUserPickedAndItsEntryIsRepaired()
	{
		ProjectSessionViewModel session = await OpenAsync("Moved Project");
		string oldFile = session.ProjectFile;
		string oldRoot = session.Root;

		Assert.IsTrue(await _shell.CloseSessionAsync(session));

		string newRoot = Path.Combine(_workspace.Root, "New Place");

		await MoveFolderAsync(oldRoot, newRoot);

		_dialogs.PickedFolder = newRoot;

		ShellOpenOutcome? outcome = await _shell.BrowseForMissingProjectAsync(oldFile);

		Assert.IsNotNull(outcome);
		Assert.AreEqual(ShellOpenStatus.Opened, outcome.Status);

		RecentProject[] recents = [.. await _recents.LoadAsync()];

		Assert.AreEqual(1, recents.Length);
		Assert.AreEqual(Path.Combine(newRoot, Path.GetFileName(oldFile)), recents[0].ProjectFile);
	}

	// A folder that was just written can be held for a moment by a scanner of the machine, such as the antivirus of a CI runner, so the move is tried again for up to two seconds.
	private static async Task MoveFolderAsync(string source, string destination)
	{
		for (int attempt = 1; ; attempt++)
		{
			try
			{
				Directory.Move(source, destination);

				return;
			}
			catch (Exception exception) when (exception is IOException or UnauthorizedAccessException && attempt < 20)
			{
				await Task.Delay(100);
			}
		}
	}

	[TestMethod]
	public async Task ACanceledPickerOpensNothing()
	{
		_dialogs.PickedFolder = null;

		Assert.IsNull(await _shell.BrowseForMissingProjectAsync(Path.Combine(_workspace.Root, "Gone", "Game.trproj")));
	}

	[TestMethod]
	public async Task TheCommandsDoWhatTheMethodsDo()
	{
		string file = CreateProject("Command Project");

		_shell.OpenProjectCommand.Execute(file);

		await Task.Delay(1000);

		Assert.AreEqual(1, _shell.Sessions.Count);

		_shell.ShowStartPageCommand.Execute(null);
		Assert.IsTrue(_shell.IsStartPageShown);

		_shell.SwitchToCommand.Execute(_shell.Sessions[0]);
		Assert.AreSame(_shell.Sessions[0], _shell.ActiveSession);
	}

	[TestMethod]
	public async Task RestartingClosesEveryProjectThenAsksForTheNewProcessAndEndsTheApplication()
	{
		_ = await OpenAsync("First Project");
		_ = await OpenAsync("Second Project");

		Assert.IsTrue(await _shell.RestartAsync(@"C:\Projects\Next\Next.trproj"));

		Assert.AreEqual(0, _manager.Sessions.Count);
		CollectionAssert.AreEqual(new string?[] { @"C:\Projects\Next\Next.trproj" }, _host.Relaunches);
		Assert.AreEqual(1, _host.Exits);
	}

	[TestMethod]
	public async Task ARestartThatTheUserCancelsStartsNothing()
	{
		_dialogs.AcceptReview = false;

		_ = await OpenAsync("First Project");
		_ = await OpenAsync("Second Project");

		Assert.IsFalse(await _shell.RestartAsync());

		Assert.AreEqual(2, _manager.Sessions.Count);
		Assert.AreEqual(0, _host.Relaunches.Count);
		Assert.AreEqual(0, _host.Exits);
	}

	[TestMethod]
	public void TheExitCommandAsksTheApplicationToClose()
	{
		_shell.ExitCommand.Execute(null);

		Assert.AreEqual(1, _host.Exits);
	}

	[TestMethod]
	public async Task ASessionPreparesItsFilesOnOpenAndMountsTheStudioWhenTheViewOffersItsContainer()
	{
		ProjectSessionViewModel session = await OpenAsync("Mounted Project");
		FakeStudio studio = _studios.Studios["Mounted Project"];

		CollectionAssert.AreEqual(new[] { "Mounted Project" }, _preparation.Prepared);
		Assert.IsFalse(session.IsStarting, "The start is over: the files were made.");
		Assert.AreEqual(1, studio.Starts, "The studio runs as soon as its files are ready, whether a view wants it or not.");
		Assert.IsNull(studio.MountedInto, "No container yet: the studio is not shown until the view offers one.");

		var container = new object();

		session.AttachStudioContainer(container);

		Assert.AreSame(container, studio.MountedInto);
		Assert.IsTrue(session.StudioMount.IsMounted);

		var newer = new object();

		session.AttachStudioContainer(newer);

		Assert.AreSame(newer, studio.MountedInto, "The view of the mode was built again: the studio moves to its container.");
		Assert.AreEqual(2, studio.Mounts);
		Assert.AreEqual(1, studio.Starts, "Mounting again starts nothing twice.");
	}

	[TestMethod]
	public async Task ADetachedContainerTakesTheStudioOutAndTheNextContainerBringsItBackWithoutStartingItAgain()
	{
		ProjectSessionViewModel session = await OpenAsync("Coming And Going");
		FakeStudio studio = _studios.Studios["Coming And Going"];
		var first = new object();
		var second = new object();

		session.AttachStudioContainer(first);
		session.DetachStudioContainer(first);

		CollectionAssert.AreEqual(new[] { first }, studio.Unmounted);
		Assert.IsNull(studio.MountedInto);
		Assert.IsFalse(session.StudioMount.IsMounted);

		session.AttachStudioContainer(second);

		Assert.AreSame(second, studio.MountedInto);
		Assert.IsTrue(session.StudioMount.IsMounted);
		Assert.AreEqual(2, studio.Mounts);
		Assert.AreEqual(1, studio.Starts);
	}

	[TestMethod]
	public async Task AViewThatGoesAwayAfterTheNewOneAppeared_DoesNotTakeTheStudioOutOfTheNewContainer()
	{
		ProjectSessionViewModel session = await OpenAsync("Late Unload");
		FakeStudio studio = _studios.Studios["Late Unload"];
		var old = new object();
		var fresh = new object();

		session.AttachStudioContainer(old);
		session.AttachStudioContainer(fresh);
		session.DetachStudioContainer(old);

		Assert.AreSame(fresh, studio.MountedInto, "The old view says that it went away after the new one offered its container.");
		Assert.AreEqual(0, studio.Unmounted.Count);
		Assert.IsTrue(session.StudioMount.IsMounted);

		session.DetachStudioContainer(fresh);

		Assert.IsNull(studio.MountedInto);
	}

	[TestMethod]
	public async Task TheStudiosOfTwoSessionsMountOneAfterTheOtherIntoTheContainersOfTheirViews()
	{
		ProjectSessionViewModel first = await OpenAsync("Session One");
		ProjectSessionViewModel second = await OpenAsync("Session Two");
		FakeStudio studioOne = _studios.Studios["Session One"];
		FakeStudio studioTwo = _studios.Studios["Session Two"];
		var containerOne = new object();
		var containerTwo = new object();

		first.AttachStudioContainer(containerOne);
		first.DetachStudioContainer(containerOne);
		second.AttachStudioContainer(containerTwo);

		Assert.IsNull(studioOne.MountedInto);
		Assert.AreSame(containerTwo, studioTwo.MountedInto);
		Assert.AreEqual(1, studioOne.Starts);
		Assert.AreEqual(1, studioTwo.Starts, "Both studios run; only the one in front is shown.");
	}

	[TestMethod]
	public async Task TheShellTellsEveryStudioThatTheWindowWentToTheBackground()
	{
		_ = await OpenAsync("Background One");
		_ = await OpenAsync("Background Two");

		_shell.NotifyWindowDeactivated();

		Assert.AreEqual(1, _studios.Studios["Background One"].Deactivations);
		Assert.AreEqual(1, _studios.Studios["Background Two"].Deactivations);
	}

	[TestMethod]
	public async Task TheScriptRequestsOfASessionAreTheOnesOfItsOwnStudio_AndASessionWithoutAStudioChangesNothing()
	{
		var requests = new RecordingScriptRequests();

		_studios.Configure = studio => studio.ScriptRequests = requests;

		ProjectSessionViewModel session = await OpenAsync("Requests Project");

		Assert.AreSame(requests, session.ScriptRequests);

		_studios.Configure = null;
		_studios.NoStudio = true;

		ProjectSessionViewModel plain = await OpenAsync("Plain Project");

		Assert.AreSame(NoScriptRequests.Instance, plain.ScriptRequests);
		Assert.AreEqual(new LevelScriptStatus(false, false), await plain.ScriptRequests.GetLevelStatusAsync("Temple"));
	}

	[TestMethod]
	public async Task AContainerThatComesBeforeTheFilesWaitsForThem()
	{
		_preparation.Gate = new TaskCompletionSource();

		ProjectSessionViewModel session = await OpenAsync("Slow Project");
		FakeStudio studio = _studios.Studios["Slow Project"];
		var container = new object();

		Assert.IsTrue(session.IsStarting);

		session.AttachStudioContainer(container);

		Assert.IsNull(studio.MountedInto, "The files are not ready.");
		Assert.AreEqual(0, studio.Starts);

		_preparation.Gate.SetResult();

		await WaitUntilAsync(() => !session.IsStarting);

		Assert.AreSame(container, studio.MountedInto);
	}

	[TestMethod]
	public async Task ASessionThatClosesWhileItsFilesAreMadeMountsNothing()
	{
		_preparation.Gate = new TaskCompletionSource();

		ProjectSessionViewModel session = await OpenAsync("Closing Project");
		FakeStudio studio = _studios.Studios["Closing Project"];

		session.AttachStudioContainer(new object());

		Assert.IsTrue(await _shell.CloseSessionAsync(session));

		_preparation.Gate.SetResult();

		await WaitUntilAsync(() => !session.IsStarting);

		Assert.IsNull(studio.MountedInto);
		Assert.AreEqual(0, studio.Starts, "A session that closes while its files are made starts nothing.");
		Assert.IsTrue(session.IsClosing);
	}

	[TestMethod]
	public async Task FilesThatCannotBeMadeDoNotStopTheStudioFromMounting()
	{
		_preparation.Failure = new IOException("disk full");

		ProjectSessionViewModel session = await OpenAsync("Failing Project");
		var container = new object();

		session.AttachStudioContainer(container);

		Assert.AreSame(container, _studios.Studios["Failing Project"].MountedInto);
	}

	private static async Task WaitUntilAsync(Func<bool> condition)
	{
		for (int attempt = 0; attempt < 200 && !condition(); attempt++)
			await Task.Delay(10);

		Assert.IsTrue(condition(), "The condition did not become true.");
	}
}
