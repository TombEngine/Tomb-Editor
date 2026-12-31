using Nickelony.Toolkit.AsyncCoordination.Threading;
using Nickelony.Toolkit.AsyncCoordination.Wpf;
using Nickelony.Toolkit.SingleInstance;
using TombIDE.Core.EnginePackages;
using TombIDE.Core.Engines;
using TombIDE.Core.EngineUpdate;
using TombIDE.Core.Projects;
using TombIDE.Core.Recents;
using TombIDE.Core.Tests.Shell;
using TombIDE.ExtensionHosting;
using TombIDE.Extensions;
using TombIDE.Presentation.EngineUpdate;
using TombIDE.Presentation.Rename;
using TombIDE.Presentation.Shell;
using TombIDE.Tests.Infrastructure;
using TombIDE.Views;
using TombLib.Extensions;
using TombLib.Extensions.Hosting;
using TombLib.Updates;
using TombLib.Workbench.LevelFiles;
using EngineIds = TombIDE.Fixtures.EngineIds;
using ProjectLevel = TombIDE.Extensions.ProjectLevel;
using ProjectProblem = TombIDE.Extensions.ProjectProblem;

namespace TombIDE.Tests.Hosting;

/// <summary>
/// The open projects as extensions see them, over a whole shell: what they read, what they hear, and what opening and closing does beside the work of the user.
/// </summary>
[TestClass]
[DoNotParallelize]
public class OpenProjectsTests
{
	private readonly RecordedMessages _messages = new();
	private readonly List<string> _heard = [];

	private ShellParts _parts = null!;

	[TestInitialize]
	public void Create()
		=> _parts = new ShellParts();

	[TestCleanup]
	public void Delete()
		=> _parts.Dispose();

	private OpenProjects CreateProjects(IUiDispatcher? dispatcher = null)
	{
		var opening = new ProjectOpening(_parts.Shell, _parts.Text);
		var renaming = new ProjectRenaming(_parts.Shell, opening, new ProjectRenameSteps(new ProjectRenamer(), _parts.Recents), _parts.Probe, _parts.Text);

		return new OpenProjects(_parts.Shell, opening, renaming, _parts.EngineStatus, _parts.Recents, new RecentProjectSummaryReader(EngineCatalog.BuiltIn), new ExtensionNotices(_messages, dispatcher), dispatcher);
	}

	private OpenProjects Listen(OpenProjects projects)
	{
		projects.Opened += notice => Hear("opened " + notice.Project.Name);
		projects.Changed += notice => Hear("changed " + notice.Project.Name);
		projects.Closed += notice => Hear("closed " + notice.Project.Name);
		projects.FrontChanged += notice => Hear("front " + (notice.Project?.Name ?? "none"));

		return projects;

		Task Hear(string what)
		{
			_heard.Add(what);

			return Task.CompletedTask;
		}
	}

	private string TakeHeard()
	{
		string heard = string.Join(", ", _heard);

		_heard.Clear();

		return heard;
	}

	[TestMethod]
	[Timeout(120000)]
	public void TheProjectsAreCopies_InTheOrderInWhichTheyWereOpened() => WpfTestHost.Run(() =>
	{
		OpenProjects projects = CreateProjects();

		Assert.IsNull(projects.Front, "The start page is in front.");
		Assert.AreEqual(0, projects.GetAll().Count);

		ProjectSessionViewModel first = WpfTestHost.Await(_parts.OpenAsync("First"));
		ProjectSessionViewModel second = WpfTestHost.Await(_parts.OpenAsync("Second"));

		Assert.AreEqual(second.ProjectFile, projects.Front?.FileName);
		_parts.Shell.SwitchTo(first);

		GameProject front = projects.Front!;
		Project project = first.Session.Project;

		Assert.AreEqual((first.ProjectFile, "First", project.Engine.Id, first.Root), (front.FileName, front.Name, front.EngineId, front.Folder));
		Assert.AreEqual((project.EngineRoot, project.LevelsDirectory, project.ScriptDirectory), (front.EngineFolder, front.LevelsFolder, front.ScriptFolder));
		Assert.IsTrue(new TombLib.Extensions.GameData.EngineCatalog().Engines.Any(engine => engine.Name == front.Engine && engine.Name == project.Engine.LevelFormat), front.Engine);
		Assert.AreEqual("First, Second", string.Join(", ", projects.GetAll().Select(static each => each.Name)));
		Assert.AreEqual(front, projects.GetAll()[0]);

		_parts.Shell.ShowStartPage();
		Assert.IsNull(projects.Front);
		Assert.AreEqual(2, projects.GetAll().Count, "They stay open behind the start page.");
	});

	[TestMethod]
	[Timeout(120000)]
	public void TheLevelsAreThoseOfTheList_WithTheFileThatIsBuilt() => WpfTestHost.Run(() =>
	{
		OpenProjects projects = CreateProjects();
		ProjectSessionViewModel session = WpfTestHost.Await(_parts.OpenAsync("First"));
		ProjectId id = projects.Front!.Id;

		IReadOnlyList<ProjectLevel> levels = WpfTestHost.Await(projects.GetLevelsAsync(id))!;

		Assert.AreEqual("Moss Garden, Salt Cellar, Harbor Vault", string.Join(", ", levels.Select(static level => level.Name)));
		Assert.IsTrue(levels.All(static level => !level.IsMissing && File.Exists(level.FileName) && Path.GetDirectoryName(level.FileName) == level.Folder));

		string newer = Path.Combine(levels[1].Folder, "Later.prj2");

		File.WriteAllText(newer, string.Empty);
		File.SetLastWriteTimeUtc(newer, DateTime.UtcNow.AddHours(1));
		Directory.Delete(levels[0].Folder, recursive: true);

		IReadOnlyList<ProjectLevel> later = WpfTestHost.Await(projects.GetLevelsAsync(id))!;

		Assert.AreEqual((true, null), (later[0].IsMissing, later[0].FileName));
		Assert.AreEqual(newer, later[1].FileName, "The user chose none, so it is the one that was saved last.");
		Assert.IsFalse(levels[0].IsMissing, "What the extension kept does not change.");

		Assert.IsTrue(WpfTestHost.Await(_parts.Shell.CloseSessionAsync(session)));
		Assert.IsNull(WpfTestHost.Await(projects.GetLevelsAsync(id)));
	});

	[TestMethod]
	[Timeout(120000)]
	public void TheDetailsAreThoseOfNow_AndAFileThatIsGoneIsNotNamed() => WpfTestHost.Run(() =>
	{
		OpenProjects projects = CreateProjects();
		ProjectSessionViewModel session = WpfTestHost.Await(_parts.OpenAsync("First"));
		ProjectId id = projects.Front!.Id;

		_ = WpfTestHost.Await(session.Session.UpdateDocumentAsync(static document => document with { DefaultLanguage = "Polish", Languages = ["Polish", "English"] }));

		Project project = session.Session.Project;
		ProjectDetails details = WpfTestHost.Await(projects.GetDetailsAsync(id))!;

		Assert.AreEqual(("Polish", "Polish, English"), (details.DefaultLanguage, string.Join(", ", details.Languages)));
		Assert.AreEqual((project.FindLauncher(), project.FindMainScript()), (details.Launcher, details.MainScript));
		Assert.IsTrue(File.Exists(details.Launcher) && File.Exists(details.MainScript));

		File.Delete(details.MainScript!);
		Assert.IsNull(WpfTestHost.Await(projects.GetDetailsAsync(id))!.MainScript);

		Assert.IsTrue(WpfTestHost.Await(_parts.Shell.CloseSessionAsync(session)));
		Assert.IsNull(WpfTestHost.Await(projects.GetDetailsAsync(id)));
	});

	[TestMethod]
	[Timeout(120000)]
	public void TheExtensionHearsWhatTheUserDoes() => WpfTestHost.Run(() =>
	{
		OpenProjects projects = Listen(CreateProjects());
		ProjectSessionViewModel first = WpfTestHost.Await(_parts.OpenAsync("First"));

		WpfTestHost.Await(first.WhenStartedAsync());
		Assert.AreEqual("opened First, front First", TakeHeard());

		_ = WpfTestHost.Await(_parts.OpenAsync("Second"));
		Assert.AreEqual("opened Second, front Second", TakeHeard());

		_ = WpfTestHost.Await(first.Session.UpdateDocumentAsync(static document => document with { Levels = [document.Levels[1]] }));
		Assert.AreEqual("changed First", TakeHeard(), "A project in the background is followed too.");

		_ = WpfTestHost.Await(first.Session.UpdateDocumentAsync(static document => document with { DefaultLanguage = "Polish", Languages = ["Polish"] }));
		Assert.AreEqual(string.Empty, TakeHeard(), "Nothing of it is in what an extension gets.");

		_parts.Shell.SwitchTo(first);
		Assert.AreEqual("front First", TakeHeard());

		Assert.IsTrue(WpfTestHost.Await(_parts.Shell.CloseSessionAsync(first)));
		Assert.AreEqual("closed First", TakeHeard().Split(", ")[0]);
		Assert.AreEqual("Second", projects.Front?.Name);
	});

	[TestMethod]
	[Timeout(120000)]
	public void ChangesThatComeTogetherAreToldOnce_InALaterTurn_AndAnExtensionThatFailsDoesNotKeepThemFromTheOthers() => WpfTestHost.Run(() =>
	{
		var dispatcher = new QueuedDispatcher();
		OpenProjects projects = CreateProjects(dispatcher);

		projects.Opened += _ => throw new InvalidOperationException("No luck.");
		_ = Listen(projects);

		ProjectSessionViewModel first = WpfTestHost.Await(_parts.OpenAsync("First"));

		_ = WpfTestHost.Await(first.Session.UpdateDocumentAsync(static document => document with { Levels = [] }));
		Assert.AreEqual(string.Empty, TakeHeard());

		dispatcher.RunPosted();
		Assert.AreEqual("opened First, front First", TakeHeard());
		StringAssert.Contains(_messages.Shown.Single(), "No luck.");

		// What opened and closed between two turns is no news.
		Assert.IsTrue(WpfTestHost.Await(_parts.Shell.CloseSessionAsync(WpfTestHost.Await(_parts.OpenAsync("Second")))));
		dispatcher.RunPosted();
		Assert.AreEqual(string.Empty, TakeHeard());
	});

	[TestMethod]
	[Timeout(120000)]
	public void AnExtensionOpensAndClosesAsTheUserDoes() => WpfTestHost.Run(() =>
	{
		OpenProjects projects = Listen(CreateProjects());
		string file = _parts.CreateProject("First");
		ProjectOutcome opened = WpfTestHost.Await(projects.OpenAsync(file));

		Assert.AreEqual((OutcomeKind.Done, null), (opened.Kind, opened.Reason));
		Assert.AreEqual(projects.Front, opened.Project);
		Assert.IsFalse(_parts.Shell.ActiveSession!.IsStarting);
		Assert.AreEqual(opened.Project!.FileName, WpfTestHost.Await(_parts.Recents.LoadAsync()).Single().ProjectFile, "It is in the list of the start page.");

		_ = WpfTestHost.Await(_parts.OpenAsync("Second"));

		ProjectOutcome again = WpfTestHost.Await(projects.OpenAsync(opened.Project.FileName));

		Assert.AreEqual((OutcomeKind.Unchanged, opened.Project), (again.Kind, again.Project));
		Assert.AreEqual("First", projects.Front?.Name, "It came to the front.");

		ProjectId id = opened.Project.Id;
		FakeStudio studio = _parts.Studios.Studios["First"];

		Assert.AreEqual(OutcomeKind.Done, WpfTestHost.Await(projects.CloseAsync(id)).Kind);
		Assert.AreEqual((1, 1), (studio.CloseRequests, studio.Stops));
		Assert.AreEqual("Second", projects.GetAll().Single().Name);
		Assert.AreEqual(OutcomeKind.Unchanged, WpfTestHost.Await(projects.CloseAsync(id)).Kind, "It is not open any more.");
		Assert.AreNotEqual(id, WpfTestHost.Await(projects.OpenAsync(opened.Project.FileName)).Project!.Id, "A project that is opened again is another one.");
	});

	[TestMethod]
	[Timeout(120000)]
	public void TheUserCanKeepAProjectOpen_AndIsAskedOnce() => WpfTestHost.Run(() =>
	{
		OpenProjects projects = CreateProjects();
		ProjectSessionViewModel first = WpfTestHost.Await(_parts.OpenAsync("First"));
		ProjectId id = projects.Front!.Id;
		FakeStudio studio = _parts.Studios.Studios["First"];
		ProjectOutcome? second = null;

		studio.HasUnsavedWork = true;
		studio.AgreesToClose = false;

		// Another extension that wants the same while the user is asked.
		studio.WhenAsked = () => second = WpfTestHost.Await(projects.CloseAsync(id));

		ProjectOutcome kept = WpfTestHost.Await(projects.CloseAsync(id));

		Assert.AreEqual(OutcomeKind.Refused, kept.Kind);
		StringAssert.Contains(kept.Reason, "KeptOpen");
		Assert.AreEqual(RefusalKind.Declined, kept.Refusal);
		Assert.AreEqual(projects.Front, kept.Project);
		Assert.AreEqual(1, studio.CloseRequests);
		Assert.AreEqual(OutcomeKind.Refused, second?.Kind);
		StringAssert.Contains(second!.Reason, "Closing");
		Assert.AreEqual(RefusalKind.Busy, second.Refusal);
		CollectionAssert.Contains(_parts.Shell.Sessions, first);

		studio.WhenAsked = null;
		studio.AgreesToClose = true;
		Assert.AreEqual(OutcomeKind.Done, WpfTestHost.Await(projects.CloseAsync(id)).Kind);
	});

	[TestMethod]
	[Timeout(120000)]
	public void WhatCannotBeDoneIsRefusedWithoutABox() => WpfTestHost.Run(() =>
	{
		OpenProjects projects = CreateProjects();
		string folder = _parts.Workspace.Root;

		Check("InvalidFileType", projects.OpenAsync(Path.Combine(folder, "readme.txt")));
		Check("FileMissing", projects.OpenAsync(Path.Combine(folder, "Gone.trproj")));
		_ = Assert.ThrowsException<ArgumentException>(() => projects.OpenAsync("Gone.trproj"));
		Assert.AreEqual(0, projects.GetAll().Count);

		ProjectSessionViewModel first = WpfTestHost.Await(_parts.OpenAsync("First"));

		WpfTestHost.Await(first.WhenStartedAsync());

		using (first.BeginOperation("Publish"))
			Check("Busy.Message", projects.CloseAsync(projects.Front!.Id));

		Assert.AreEqual(1, projects.GetAll().Count);
		Assert.AreEqual(0, _parts.Prompts.Errors.Count + _parts.Prompts.Information.Count);
	});

	private static void Check(string reason, Task<ProjectOutcome> refused)
	{
		ProjectOutcome outcome = WpfTestHost.Await(refused);

		Assert.AreEqual(OutcomeKind.Refused, outcome.Kind);
		StringAssert.Contains(outcome.Reason, reason);
	}

	[TestMethod]
	[Timeout(120000)]
	public void NoProjectIsOpenedWhileTombIdeCloses() => WpfTestHost.Run(() =>
	{
		OpenProjects projects = CreateProjects();
		string next = _parts.CreateProject("Second");
		ProjectOutcome? outcome = null;

		// An extension that works on one project after another opens the next one when it hears that the last one closed.
		projects.Closed += _ =>
		{
			outcome = WpfTestHost.Await(projects.OpenAsync(next));

			return Task.CompletedTask;
		};
		_ = WpfTestHost.Await(_parts.OpenAsync("First"));

		Assert.IsTrue(WpfTestHost.Await(_parts.Shell.CloseAllAsync()));
		Assert.AreEqual(OutcomeKind.Refused, outcome?.Kind);
		StringAssert.Contains(outcome!.Reason, "ProgramCloses");
		Assert.AreEqual(0, projects.GetAll().Count);
	});

	[TestMethod]
	[DataRow(true)]
	[DataRow(false)]
	[Timeout(120000)]
	public void NoProjectIsOpenedWhenANoticeComesAfterTheProjectsClosed_AndTombIdeEnds(bool byWindow) => WpfTestHost.Run(() =>
	{
		// The notices wait for the UI thread as in the program, so the last one comes when no project is open any more.
		OpenProjects projects = CreateProjects(UiDispatcher.FromCurrent());
		string next = _parts.CreateProject("Second");
		Task<ProjectOutcome>? opening = null;
		bool isClosed = false;
		var window = new ShellWindow(_parts.Shell, new());

		window.Closed += (_, _) => isClosed = true;
		projects.Closed += _ => opening = projects.OpenAsync(next);
		window.Show();
		_ = WpfTestHost.Await(_parts.OpenAsync("First"));
		WpfTestHost.Flush();

		if (byWindow)
			window.Close();
		else
			Assert.IsTrue(WpfTestHost.Await(_parts.Shell.RestartAsync()));

		WpfTestHost.WaitUntil(() => opening is not null, "the notice came");
		Check("ProgramCloses", opening!);
		Assert.AreEqual(0, projects.GetAll().Count);

		if (!byWindow)
			window.Close();

		WpfTestHost.WaitUntil(() => isClosed, "the window closed");
	});

	[TestMethod]
	[Timeout(120000)]
	public void AProjectCanBeOpenedAgain_WhenTheProjectsClosedAndTombIdeStays() => WpfTestHost.Run(() =>
	{
		OpenProjects projects = CreateProjects();
		ProjectSessionViewModel first = WpfTestHost.Await(_parts.OpenAsync("First"));
		string next = _parts.CreateProject("Second");

		_parts.Studios.Studios["First"].HasUnsavedWork = true;
		_parts.Studios.Studios["First"].AgreesToClose = false;
		Assert.IsFalse(WpfTestHost.Await(_parts.Shell.CloseAllToEndAsync()), "The user keeps it open.");
		Assert.AreEqual(OutcomeKind.Done, WpfTestHost.Await(projects.OpenAsync(next)).Kind);

		_parts.Studios.Studios["First"].AgreesToClose = true;
		Assert.IsTrue(WpfTestHost.Await(_parts.Shell.CloseAllAsync()), "An update closes the projects first and may not be installed.");
		Assert.AreEqual(OutcomeKind.Done, WpfTestHost.Await(projects.OpenAsync(first.ProjectFile)).Kind);
	});

	// Another tool installs an update and asks TombIDE to close. It gives up before the answer comes, so the projects close and TombIDE stays.
	[TestMethod]
	[Timeout(120000)]
	public void AProjectCanBeOpenedAgain_WhenAnotherToolGaveUpItsUpdate() => WpfTestHost.Run(() =>
	{
		OpenProjects projects = CreateProjects();
		string next = _parts.CreateProject("Second");
		var window = new ShellWindow(_parts.Shell, new());

		window.Show();
		_ = WpfTestHost.Await(_parts.OpenAsync("First"));

		using (SuiteCloseSlot slot = Program.AcquireCloseSlot(window, _parts.Shell)!)
		{
			var request = new SingleInstanceCloseRequest { AppNames = [slot.Name], AnswerTimeout = TimeSpan.FromMilliseconds(500), ExitTimeout = TimeSpan.FromSeconds(1) };

			// This thread answers only after the request ended, as a user who is away does.
			_ = SingleInstanceCloser.CloseAsync(request).ContinueWith(static _ => { }, TaskScheduler.Default).Wait(TimeSpan.FromSeconds(30));
			WpfTestHost.WaitUntil(() => _parts.Shell.Sessions.Count == 0, "the projects closed");
			WpfTestHost.Flush();
		}

		Assert.IsTrue(window.IsVisible);
		Assert.AreEqual(OutcomeKind.Done, WpfTestHost.Await(projects.OpenAsync(next)).Kind);
		window.Close();
	});

	[TestMethod]
	[Timeout(120000)]
	public void ACanceledCallDoesNothing_AndACanceledWaitLeavesTheProjectOpen() => WpfTestHost.Run(() =>
	{
		OpenProjects projects = CreateProjects();
		string file = _parts.CreateProject("First");
		using var cancellation = new CancellationTokenSource();
		TaskCompletionSource gate = new();

		_parts.Preparation.Gate = gate;

		Task<ProjectOutcome> opening = projects.OpenAsync(file, cancellation.Token);

		WpfTestHost.WaitUntil(() => projects.GetAll().Count == 1, "the project is in the list");
		cancellation.Cancel();
		_ = Assert.ThrowsException<TaskCanceledException>(() => WpfTestHost.Await(opening));

		ProjectId id = projects.GetAll().Single().Id;

		_ = Assert.ThrowsException<OperationCanceledException>(() => WpfTestHost.Await(projects.CloseAsync(id, cancellation.Token)));
		_ = Assert.ThrowsException<OperationCanceledException>(() => WpfTestHost.Await(projects.GetLevelsAsync(id, cancellation.Token)));
		Assert.AreEqual(1, projects.GetAll().Count);

		// Closing waits for the start, as the files are still being made.
		Task<ProjectOutcome> closing = projects.CloseAsync(id);

		Assert.IsFalse(closing.IsCompleted);
		gate.SetResult();
		Assert.AreEqual(OutcomeKind.Done, WpfTestHost.Await(closing).Kind);
	});

	[TestMethod]
	[Timeout(120000)]
	public void AStartThatTheUserCancelsIsRefused() => WpfTestHost.Run(() =>
	{
		OpenProjects projects = CreateProjects();
		TaskCompletionSource gate = new();

		_parts.Preparation.Gate = gate;

		Task<ProjectOutcome> opening = projects.OpenAsync(_parts.CreateProject("First"));

		WpfTestHost.WaitUntil(() => _parts.Shell.ActiveSession is not null, "the project is in front");
		_parts.Shell.ActiveSession!.Loading.CancelCommand.Execute(null);
		gate.SetResult();

		ProjectOutcome outcome = WpfTestHost.Await(opening);

		Assert.AreEqual((OutcomeKind.Refused, null), (outcome.Kind, outcome.Project));
		StringAssert.Contains(outcome.Reason, "OpenCanceled");
		Assert.AreEqual(RefusalKind.Declined, outcome.Refusal);
	});

	[TestMethod]
	[Timeout(120000)]
	public void CallsFromAnotherThreadAreDoneOnTheUiThread() => WpfTestHost.Run(() =>
	{
		OpenProjects projects = CreateProjects(UiDispatcher.FromCurrent());
		string file = _parts.CreateProject("First");
		int thread = 0;

		projects.Opened += _ =>
		{
			thread = Environment.CurrentManagedThreadId;

			return Task.CompletedTask;
		};

		string names = WpfTestHost.Await(Task.Run(async () =>
		{
			ProjectOutcome opened = await projects.OpenAsync(file).ConfigureAwait(false);
			string all = string.Join(", ", projects.GetAll().Select(static project => project.Name));
			int levels = (await projects.GetLevelsAsync(opened.Project!.Id).ConfigureAwait(false))!.Count;
			ProjectOutcome closed = await projects.CloseAsync(opened.Project.Id).ConfigureAwait(false);

			return $"{all} {levels} {closed.Kind} {projects.GetAll().Count}";
		}));

		Assert.AreEqual("First 3 Done 0", names);
		Assert.AreEqual(Environment.CurrentManagedThreadId, thread);
	});

	private static void Check(string reason, RefusalKind kind, Task<ProjectOutcome> refused)
	{
		ProjectOutcome outcome = WpfTestHost.Await(refused);

		Assert.AreEqual((OutcomeKind.Refused, kind), (outcome.Kind, outcome.Refusal), outcome.Reason);
		StringAssert.Contains(outcome.Reason, reason);
	}

	[TestMethod]
	[Timeout(120000)]
	public void ARenamedProjectKeepsItsId_AndItsFolderUnlessItIsAskedFor() => WpfTestHost.Run(() =>
	{
		OpenProjects projects = Listen(CreateProjects());
		ProjectSessionViewModel session = WpfTestHost.Await(_parts.OpenAsync("First"));
		ProjectId id = projects.Front!.Id;
		string folder = session.Root;

		_ = TakeHeard();

		ProjectOutcome renamed = WpfTestHost.Await(projects.RenameAsync(id, new ProjectRename("First 1.1")));

		Assert.AreEqual((OutcomeKind.Done, id, "First 1.1", folder, 0), (renamed.Kind, renamed.Project!.Id, renamed.Project.Name, renamed.Project.Folder, renamed.Warnings.Count), renamed.Reason);
		Assert.IsTrue(File.Exists(renamed.Project.FileName));
		StringAssert.Contains(TakeHeard(), "changed First 1.1");
		Assert.AreEqual(OutcomeKind.Unchanged, WpfTestHost.Await(projects.RenameAsync(id, new ProjectRename("First 1.1"))).Kind);

		ProjectOutcome moved = WpfTestHost.Await(projects.RenameAsync(id, new ProjectRename("First 1.1") { RenamesFolder = true }));

		Assert.AreEqual((OutcomeKind.Done, "First 1.1", id), (moved.Kind, Path.GetFileName(moved.Project!.Folder), moved.Project.Id), moved.Reason);
		Assert.IsFalse(Directory.Exists(folder));
		Assert.IsFalse(session.HasOperation);
		CollectionAssert.Contains(WpfTestHost.Await(projects.GetRecentAsync()).Select(static project => project.FileName).ToArray(), moved.Project.FileName);
	});

	[TestMethod]
	[Timeout(120000)]
	public void ARenameThatIsNotPossibleChangesNothing_AndAsksNothing() => WpfTestHost.Run(() =>
	{
		OpenProjects projects = CreateProjects();
		ProjectSessionViewModel session = WpfTestHost.Await(_parts.OpenAsync("First"));
		ProjectId id = projects.Front!.Id;
		GameProject before = projects.Front;
		var folder = new ProjectRename("Second") { RenamesFolder = true };
		string taken = Path.Combine(Path.GetDirectoryName(session.Root)!, "Second");

		_parts.Studios.Studios["First"].HasUnsavedWork = true;
		Check("ErrorEmpty", RefusalKind.NotPossible, projects.RenameAsync(id, new ProjectRename(" ")));
		Check("ErrorReserved", RefusalKind.NotPossible, projects.RenameAsync(id, new ProjectRename("Engine")));

		File.WriteAllText(Path.Combine(session.Root, "Other.trproj"), string.Empty);
		Check("ErrorFileExists", RefusalKind.NotPossible, projects.RenameAsync(id, new ProjectRename("Other")));

		_ = Directory.CreateDirectory(taken);
		Check("ErrorFolderExists", RefusalKind.NotPossible, projects.RenameAsync(id, folder));
		Directory.Delete(taken);

		_parts.Probe.Running.Add("PLAY.exe");
		Check("GameRuns", RefusalKind.Busy, projects.RenameAsync(id, folder));
		_parts.Probe.Running.Clear();

		IReadOnlyList<ProjectLevel> levels = WpfTestHost.Await(projects.GetLevelsAsync(id))!;
		string unlisted = Path.Combine(session.Root, "Drafts", "Draft.prj2");

		_ = Directory.CreateDirectory(Path.GetDirectoryName(unlisted)!);
		File.Copy(levels[0].FileName!, unlisted);
		Assert.IsTrue(levels[2].IsOutside);

		foreach (string open in new[] { levels[0].FileName!, levels[2].FileName!, unlisted })
		{
			using (new Mutex(false, OpenLevelFiles.GetMarkName(open)))
				Check("OpenInEditor", RefusalKind.Busy, projects.RenameAsync(id, folder));
		}

		using (session.BeginOperation("Publish"))
			Check("Busy.Message", RefusalKind.Busy, projects.RenameAsync(id, new ProjectRename("Second")));

		File.SetAttributes(session.ProjectFile, FileAttributes.ReadOnly);
		Check("ProjectFileReadOnly", RefusalKind.NotPossible, projects.RenameAsync(id, new ProjectRename("Second")));
		File.SetAttributes(session.ProjectFile, FileAttributes.Normal);

		Assert.AreEqual(before, projects.Front);
		Assert.AreEqual(0, _parts.Studios.Studios["First"].CloseRequests);
	});

	[TestMethod]
	[Timeout(120000)]
	public void TheUserIsAskedBeforeTheFolderOfUnsavedTextMoves() => WpfTestHost.Run(() =>
	{
		OpenProjects projects = CreateProjects();
		ProjectSessionViewModel session = WpfTestHost.Await(_parts.OpenAsync("First"));
		ProjectId id = projects.Front!.Id;
		FakeStudio studio = _parts.Studios.Studios["First"];
		var rename = new ProjectRename("Second") { RenamesFolder = true };

		_ = WpfTestHost.Await(_parts.OpenAsync("Other"));
		studio.HasUnsavedWork = true;
		studio.AgreesToClose = false;

		Check("NotRenamed", RefusalKind.Declined, projects.RenameAsync(id, rename));
		Assert.AreEqual((1, "First"), (studio.CloseRequests, session.Name));
		Assert.AreSame(session, _parts.Shell.ActiveSession);

		studio.AgreesToClose = true;
		Assert.AreEqual(OutcomeKind.Done, WpfTestHost.Await(projects.RenameAsync(id, rename)).Kind);
	});

	[TestMethod]
	[Timeout(120000)]
	public void WhatStartsWhileTheUserIsAskedKeepsTheFolder() => WpfTestHost.Run(() =>
	{
		OpenProjects projects = CreateProjects();
		ProjectSessionViewModel session = WpfTestHost.Await(_parts.OpenAsync("First"));
		ProjectId id = projects.Front!.Id;
		FakeStudio studio = _parts.Studios.Studios["First"];
		var rename = new ProjectRename("Second") { RenamesFolder = true };
		string level = WpfTestHost.Await(projects.GetLevelsAsync(id))![0].FileName!;
		string folder = session.Root;
		Mutex? editor = null;

		studio.HasUnsavedWork = true;
		studio.WhenAsked = () => _parts.Probe.Running.Add("PLAY.exe");
		Check("GameRuns", RefusalKind.Busy, projects.RenameAsync(id, rename));
		_parts.Probe.Running.Clear();

		studio.WhenAsked = () => editor = new Mutex(false, OpenLevelFiles.GetMarkName(level));

		try
		{
			Check("OpenInEditor", RefusalKind.Busy, projects.RenameAsync(id, rename));
		}
		finally
		{
			editor?.Dispose();
		}

		Assert.AreEqual((2, 0, folder, "First"), (studio.CloseRequests, studio.Stops, session.Root, session.Name));
		Assert.IsFalse(session.HasOperation);

		studio.WhenAsked = null;
		Assert.AreEqual(OutcomeKind.Done, WpfTestHost.Await(projects.RenameAsync(id, rename)).Kind);
	});

	[TestMethod]
	[Timeout(120000)]
	public void AFolderThatCannotGoBackIsTold() => WpfTestHost.Run(() =>
	{
		ProjectSessionViewModel session = WpfTestHost.Await(_parts.OpenAsync("First"));
		var opening = new ProjectOpening(_parts.Shell, _parts.Text);
		var renaming = new ProjectRenaming(_parts.Shell, opening, new ProjectRenameSteps(new BreakingRenamer(), _parts.Recents), _parts.Probe, _parts.Text);

		Check("FolderMoved", RefusalKind.Failed, renaming.RenameAsync(new ProjectId(session.Session.Id), new ProjectRename("Second") { RenamesFolder = true }, CancellationToken.None));
		Assert.IsFalse(session.HasOperation);
	});

	[TestMethod]
	[Timeout(120000)]
	public void TheEngineAndTheListOfTheStartPageAreRead() => WpfTestHost.Run(() =>
	{
		OpenProjects projects = CreateProjects();
		ProjectSessionViewModel session = WpfTestHost.Await(_parts.OpenAsync("First"));
		ProjectId id = projects.Front!.Id;

		_parts.EngineUpdates.Status = static project => new EngineUpdateStatus(project.Engine, new Version(1, 2), new Version(1, 3), EngineUpdateState.Available, BlockReason: null, Package: null, ["Engine/Tomb1Main.exe", "Engine/shaders"]);
		WpfTestHost.Await(_parts.EngineStatus.For(session).RefreshAsync());

		ProjectEngineStatus status = WpfTestHost.Await(projects.GetEngineStatusAsync(id))!;

		Assert.AreEqual((EngineUpdate.Available, session.EngineName, "1.2", "1.3"), (status.Update, status.EngineName, status.Installed, status.Latest));
		Assert.AreEqual("Engine/Tomb1Main.exe, Engine/shaders", string.Join(", ", status.ReplacedPaths));

		// A version that TombIDE cannot update is not replaced, whatever the status lists.
		_parts.EngineUpdates.Status = static project => new EngineUpdateStatus(project.Engine, new Version(1, 4), new Version(1, 3), EngineUpdateState.NewerThanPackage, BlockReason: null, Package: null, ["Engine/Tomb1Main.exe"]);
		WpfTestHost.Await(_parts.EngineStatus.For(session).RefreshAsync());
		Assert.AreEqual(0, WpfTestHost.Await(projects.GetEngineStatusAsync(id))!.ReplacedPaths.Count);

		string gone = _parts.CreateProject("Gone");

		_ = WpfTestHost.Await(_parts.Recents.AddAsync(gone));
		File.Delete(gone);

		IReadOnlyList<TombIDE.Extensions.RecentProject> recent = WpfTestHost.Await(projects.GetRecentAsync());

		Assert.AreEqual($"First False, {Path.GetFileNameWithoutExtension(gone)} True", string.Join(", ", recent.Select(static project => project.Name + " " + project.IsMissing).Order()));
		Assert.IsTrue(recent.Single(static project => !project.IsMissing) is { EngineId: not null, LastOpened: not null });

		_ = WpfTestHost.Await(_parts.Shell.CloseSessionAsync(session));
		Assert.IsNull(WpfTestHost.Await(projects.GetEngineStatusAsync(id)));
		Check("NotOpen", RefusalKind.NothingOpen, projects.RenameAsync(id, new ProjectRename("Second")));
	});

	[TestMethod]
	[Timeout(120000)]
	public void WhatIsMissingInAProject_AndWhatKeepsItFromBeingChanged_IsTold() => WpfTestHost.Run(() =>
	{
		OpenProjects projects = CreateProjects();
		ProjectSessionViewModel session = WpfTestHost.Await(_parts.OpenAsync("First"));
		ProjectId id = projects.Front!.Id;
		Project project = session.Session.Project;

		ProjectDetails Read()
			=> WpfTestHost.Await(projects.GetDetailsAsync(id))!;

		Assert.IsTrue(Read() is { Problem: null, HasOldStructure: false, ChangeObstacle: null, IsLockedForOthers: true });

		using (session.BeginOperation("Something else"))
			Assert.AreEqual((RefusalKind.Busy, "TombIDE.Shell.Busy.Message"), (Read().ChangeObstacle!.Kind, Read().ChangeObstacle!.Reason.Split('(')[0]));

		File.SetAttributes(session.ProjectFile, FileAttributes.ReadOnly);

		try
		{
			ProjectObstacle obstacle = Read().ChangeObstacle!;

			Assert.AreEqual(RefusalKind.NotPossible, obstacle.Kind);
			StringAssert.Contains(obstacle.Reason, "ProjectFileReadOnly");
		}
		finally
		{
			File.SetAttributes(session.ProjectFile, FileAttributes.Normal);
		}

		// The first of several is told.
		File.Delete(project.FindMainScript()!);
		Assert.AreEqual(ProjectProblem.NoMainScript, Read().Problem);

		Directory.Delete(project.ScriptDirectory, recursive: true);
		Assert.AreEqual(ProjectProblem.NoScriptFolder, Read().Problem);
		Assert.IsNull(Read().ChangeObstacle, "What is missing does not keep the list of the levels from being changed.");
	});

	[TestMethod]
	public void EveryProblemOfTheProgramHasOneForExtensions()
	{
		string[] mine = Enum.GetNames<ProjectProblem>();

		Assert.AreEqual(Enum.GetValues<TombIDE.Core.Projects.ProjectProblem>().Length, mine.Length);
		CollectionAssert.AllItemsAreUnique(Enum.GetValues<TombIDE.Core.Projects.ProjectProblem>().Select(ProjectCopies.ToProblem).ToArray());
	}

	[TestMethod]
	[Timeout(120000)]
	public void TheReasonAndTheObstaclesOfTheUpdatePageAreTold_AndWhereTheVersionIsFrom() => WpfTestHost.Run(() =>
	{
		OpenProjects projects = CreateProjects();
		ProjectSessionViewModel session = WpfTestHost.Await(_parts.OpenAsync("First", EngineIds.Ten));
		ProjectId id = projects.Front!.Id;

		ProjectEngineStatus Read(EngineUpdateState state, string source = BundledPackageSource.SourceName, UpdateBlockReason? reason = null)
		{
			_parts.EngineUpdates.Status = project => new EngineUpdateStatus(project.Engine, new Version(1, 2), new Version(1, 3), state, reason, new EnginePackage { Engine = project.Engine.Id, FilePath = "TEN.zip", SourceName = source }, ["Engine/Bin/"]);

			return WpfTestHost.Await(projects.GetEngineStatusAsync(id, readsAgain: true))!;
		}

		Assert.IsTrue(Read(EngineUpdateState.Available) is { Reason: null, CanReinstall: false, Obstacles.Count: 0, LatestSource: EngineSource.Program });
		Assert.IsTrue(Read(EngineUpdateState.UpToDate, InstalledPackageSource.SourceName) is { Reason: null, CanReinstall: true, Obstacles.Count: 0, LatestSource: EngineSource.User });
		Assert.IsNull(Read(EngineUpdateState.UpToDate, "Remote").LatestSource);

		_parts.EngineUpdates.Blockers.AddRange([new UpdateBlocker(UpdateBlockerKind.GameRunning, "TombEngine.exe"), new UpdateBlocker(UpdateBlockerKind.FileLocked, "Engine/Bin/x.dll"), new UpdateBlocker(UpdateBlockerKind.NotWritable, "Engine/y.dll"), new UpdateBlocker(UpdateBlockerKind.EngineFolderMissing, null)]);

		using (session.BeginOperation("Something else"))
		{
			Assert.AreEqual(
				"Busy GameRunning, Busy FileLocked, NotPossible NotWritable, NotPossible EngineFolderMissing, Busy Message",
				string.Join(", ", Read(EngineUpdateState.Available).Obstacles.Select(static obstacle => obstacle.Kind + " " + obstacle.Reason.Split('(')[0].Split('.')[^1])));

			// There is nothing that they are in the way of.
			Assert.AreEqual(0, Read(EngineUpdateState.NewerThanPackage).Obstacles.Count);
		}

		foreach ((EngineUpdateState state, string reason) in new[]
		{
			(EngineUpdateState.Blocked, "Notice.Manual.VersionTooOld"),
			(EngineUpdateState.NewerThanPackage, "Notice.Newer"),
			(EngineUpdateState.PackageUnavailable, "Page.NoPackage"),
			(EngineUpdateState.NotSupported, "Page.NotSupported")
		})
		{
			ProjectEngineStatus status = Read(state, reason: UpdateBlockReason.VersionTooOld);

			StringAssert.StartsWith(status.Reason, "TombIDE.Shell.EngineUpdate." + reason);
			Assert.IsFalse(status.CanReinstall);
		}
	});

	[TestMethod]
	[Timeout(120000)]
	public void ASourceIsToldOnlyWithAVersion() => WpfTestHost.Run(() =>
	{
		OpenProjects projects = CreateProjects();

		_ = WpfTestHost.Await(_parts.OpenAsync("First", EngineIds.Ten));

		// A package without a version in it.
		_parts.EngineUpdates.Status = project => new EngineUpdateStatus(project.Engine, new Version(1, 2), Latest: null, EngineUpdateState.PackageUnavailable, null, new EnginePackage { Engine = project.Engine.Id, FilePath = "TEN.zip", SourceName = BundledPackageSource.SourceName }, []);

		ProjectEngineStatus status = WpfTestHost.Await(projects.GetEngineStatusAsync(projects.Front!.Id, readsAgain: true))!;

		Assert.AreEqual((null, null), (status.Latest, status.LatestSource));
	});

	[TestMethod]
	[Timeout(120000)]
	public void AFreshReadingBeginsAfterTheCall_AndIsNoneWhenItFailsOrTheProjectCloses() => WpfTestHost.Run(() =>
	{
		OpenProjects projects = CreateProjects(UiDispatcher.FromCurrent());
		ProjectSessionViewModel session = WpfTestHost.Await(_parts.OpenAsync("First"));
		SessionEngineStatus engine = _parts.EngineStatus.For(session);
		ProjectId id = projects.Front!.Id;

		WpfTestHost.Await(engine.RefreshAsync());

		int reads = _parts.EngineUpdates.StatusReads;

		Assert.IsNotNull(WpfTestHost.Await(projects.GetEngineStatusAsync(id)));
		Assert.AreEqual(reads, _parts.EngineUpdates.StatusReads, "It was read a moment ago.");

		// A read runs that began before the calls. Both calls share the next one.
		var ready = new TaskCompletionSource();

		_parts.EngineUpdates.StatusReady = ready.Task;

		Task running = engine.RefreshAsync();
		Task<ProjectEngineStatus?>[] fresh = [Task.Run(() => projects.GetEngineStatusAsync(id, readsAgain: true)), Task.Run(() => projects.GetEngineStatusAsync(id, readsAgain: true))];

		WpfTestHost.Flush();
		ready.SetResult();
		WpfTestHost.Await(running);
		Assert.IsTrue(WpfTestHost.Await(Task.WhenAll(fresh)).All(static status => status is not null));
		Assert.IsTrue(_parts.EngineUpdates.StatusReads - reads is 2 or 3, "The one that ran, and what began after the calls.");

		// The former answer does not take the place of one that cannot be read.
		_parts.EngineUpdates.Status = static _ => throw new IOException("The file is gone.");
		Assert.IsNull(WpfTestHost.Await(projects.GetEngineStatusAsync(id, readsAgain: true)));
		Assert.IsNotNull(WpfTestHost.Await(projects.GetEngineStatusAsync(id)));

		_parts.EngineUpdates.Status = null;
		_parts.EngineUpdates.StatusReady = new TaskCompletionSource().Task;

		using var cancellation = new CancellationTokenSource();
		Task<ProjectEngineStatus?> canceled = projects.GetEngineStatusAsync(id, readsAgain: true, cancellation.Token);

		cancellation.Cancel();
		WpfTestHost.WaitUntil(() => canceled.IsCompleted, "the cancel");
		Assert.IsTrue(canceled.IsCanceled);
		_parts.EngineUpdates.StatusReady = Task.CompletedTask;

		var closing = new TaskCompletionSource();
		ProjectSessionViewModel second = WpfTestHost.Await(_parts.OpenAsync("Second"));

		_parts.EngineUpdates.StatusReady = closing.Task;

		Task<ProjectEngineStatus?> left = projects.GetEngineStatusAsync(projects.Front!.Id, readsAgain: true);

		Assert.IsTrue(WpfTestHost.Await(_parts.Shell.CloseSessionAsync(second)));
		closing.SetResult();
		Assert.IsNull(WpfTestHost.Await(left));
	});

	private sealed class BreakingRenamer : IProjectRenamer
	{
		public Task<ProjectRenameResult> RenameAsync(Project project, string newName, bool renameFolder, CancellationToken cancellationToken = default)
		{
			Directory.Move(project.Root, project.Root + " Second");

			throw new ProjectChangeException(ProjectChangeProblem.WriteFailed, project.FilePath, "No luck.");
		}
	}

	internal sealed class RecordedMessages : IExtensionMessages
	{
		public List<string> Shown { get; } = [];

		public void Show(string text, MessageKind kind = MessageKind.Information)
			=> Shown.Add(text);
	}
}
