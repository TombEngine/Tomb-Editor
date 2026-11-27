using TombIDE.Core.Engines;
using TombIDE.Core.Projects;
using TombIDE.Core.Recents;
using TombIDE.Core.Sessions;
using TombIDE.Fixtures;
using TombIDE.Presentation.Shell;
using TombIDE.Presentation.Shell.Pages;
using EngineIds = TombIDE.Fixtures.EngineIds;

namespace TombIDE.Core.Tests.Shell;

/// <summary>
/// The shell (plan step 4.4): several projects open at once, the one in front, the background projects, closing a session and the Close Projects review.
/// </summary>
[TestClass]
public class ShellViewModelTests
{
	private readonly RecordingPrompts _prompts = new();
	private readonly FakeDialogService _dialogs = new();
	private readonly FakeStudioFactory _studios = new();
	private readonly ProjectLockService _locks = new();
	private readonly FakeApplicationHost _host = new();
	private readonly FakePreparation _preparation = new();

	private FixtureWorkspace _workspace = null!;
	private ProjectSessionManager _manager = null!;
	private RecentProjectsStore _recents = null!;
	private ShellViewModel _shell = null!;

	[TestInitialize]
	public void CreateShell()
	{
		_workspace = new FixtureWorkspace();
		_recents = new RecentProjectsStore(Path.Combine(_workspace.Root, "config"));
		_manager = new ProjectSessionManager(new ProjectOpener(EngineCatalog.BuiltIn), _locks, new ProjectDocumentWriter(EngineCatalog.BuiltIn));

		var factory = new ProjectSessionViewModelFactory(_studios, _preparation, [new EmptySessionPageFactory()], new ImmediateDispatcher());

		_shell = new ShellViewModel(_manager, _recents, factory, _dialogs, _prompts, new KeyLocalizer(), _host);
	}

	[TestCleanup]
	public void DeleteShell()
	{
		_manager.DisposeAsync().AsTask().GetAwaiter().GetResult();
		_workspace.Dispose();
	}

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
		Assert.AreEqual("Shell.Title", _shell.WindowTitle);
		Assert.AreEqual(0, _shell.Sessions.Count);
	}

	[TestMethod]
	public async Task OpeningAProjectBringsItToTheFrontAndNotesItInTheList()
	{
		ProjectSessionViewModel session = await OpenAsync("First Project");

		Assert.AreSame(session, _shell.ActiveSession);
		Assert.IsTrue(session.IsActive);
		Assert.IsFalse(_shell.IsStartPageShown);
		Assert.AreEqual("First Project - Shell.Title", _shell.WindowTitle);
		Assert.AreEqual("First Project - Shell.Title", _shell.TitleBar.Title);

		RecentProject[] recents = [.. await _recents.LoadAsync()];

		Assert.AreEqual(1, recents.Length);
		Assert.AreEqual(session.ProjectFile, recents[0].ProjectFile);
		Assert.IsNotNull(recents[0].LastOpenedUtc);
		Assert.AreEqual(1, _prompts.Information.Count, "The project of the XML format was converted, and the user is told.");
		StringAssert.StartsWith(_prompts.Information[0], "Shell.Open.Migrated");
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
		Assert.AreEqual("Shell.CloseProjects.UnsavedNote", _dialogs.Reviews[0].UnsavedNote);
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
	public async Task AFileThatIsNotAProjectFileIsRefusedBeforeCoreIsAsked()
	{
		ShellOpenOutcome outcome = await _shell.OpenProjectAsync(Path.Combine(_workspace.Root, "Level.prj2"));

		Assert.AreEqual(ShellOpenStatus.InvalidFileType, outcome.Status);
		Assert.IsNull(outcome.Result);
		Assert.AreEqual("Shell.Open.InvalidFileType", _prompts.Errors.Single());
		Assert.AreEqual(0, _shell.Sessions.Count);
	}

	[TestMethod]
	public async Task AMissingProjectIsExplainedAndOpensNothing()
	{
		ShellOpenOutcome outcome = await _shell.OpenProjectAsync(Path.Combine(_workspace.Root, "Gone", "Game.trproj"));

		Assert.AreEqual(ShellOpenStatus.FileMissing, outcome.Status);
		StringAssert.StartsWith(_prompts.Errors.Single(), "Shell.Open.FileMissing");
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

		using ProjectLock other = _locks.TryAcquire(Path.GetDirectoryName(file) ?? string.Empty).Lock ?? throw new AssertFailedException("The lock was not acquired.");

		ShellOpenOutcome outcome = await _shell.OpenProjectAsync(file);

		Assert.AreEqual(ShellOpenStatus.LockedByAnotherProcess, outcome.Status);
		StringAssert.StartsWith(_prompts.Errors.Single(), "Shell.Open.Locked");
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

		Directory.Move(oldRoot, newRoot);

		_dialogs.PickedFolder = newRoot;

		ShellOpenOutcome? outcome = await _shell.BrowseForMissingProjectAsync(oldFile);

		Assert.IsNotNull(outcome);
		Assert.AreEqual(ShellOpenStatus.Opened, outcome.Status);

		RecentProject[] recents = [.. await _recents.LoadAsync()];

		Assert.AreEqual(1, recents.Length);
		Assert.AreEqual(Path.Combine(newRoot, Path.GetFileName(oldFile)), recents[0].ProjectFile);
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
		Assert.IsNull(studio.MountedInto, "No container yet: the studio waits for the view.");

		var container = new object();

		session.AttachStudioContainer(container);

		Assert.AreSame(container, studio.MountedInto);
		Assert.IsTrue(session.StudioMount.IsMounted);

		session.AttachStudioContainer(new object());

		Assert.AreSame(container, studio.MountedInto, "The studio mounts once.");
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
