using TombIDE.Core.EngineUpdate;
using TombIDE.Core.Engines;
using TombIDE.Core.Launching;
using TombIDE.Core.Projects;
using TombIDE.Core.Recents;
using TombIDE.Core.Sessions;
using TombIDE.Core.Settings;
using TombIDE.Fixtures;
using TombIDE.Presentation.Shell;
using TombIDE.Presentation.Shell.CodeEditors;
using TombIDE.Presentation.Shell.CommandCenter;
using TombIDE.Presentation.Rename;
using TombIDE.Presentation.Shell.Commands;
using TombIDE.Presentation.Shell.Pages;
using TombIDE.Presentation.Shell.Reload;
using TombIDE.Presentation.Shell.Switcher;
using TombIDE.Presentation.StartPage;
using EngineIds = TombIDE.Fixtures.EngineIds;

namespace TombIDE.Core.Tests.Shell;

/// <summary>
/// A whole shell on fakes: the real session manager and recent projects store on a folder of their own, and the fakes for what starts programs, asks the user and hosts the studio.
/// </summary>
internal sealed class ShellParts : IDisposable
{
	public ShellParts(IEnumerable<ISessionPageFactory>? pages = null)
	{
		Workspace = new FixtureWorkspace();
		Recents = new RecentProjectsStore(Path.Combine(Workspace.Root, "config"));
		Manager = new ProjectSessionManager(new ProjectOpener(EngineCatalog.BuiltIn), Locks, new ProjectDocumentWriter(EngineCatalog.BuiltIn));
		StatusBar = new StatusBarViewModel(Text, new InstalledVersionSource());
		Settings = new IdeSettingsStore(Path.Combine(Workspace.Root, "config"));
		CodeEditor = new CodeEditorWorkflow(VsCode, Settings, Questions, Prompts, Dialogs, Starter, Text);
		Sidebar = new SidebarViewModel(Text, Settings, new SuiteTools([]), Starter, CodeEditor, Dialogs, Prompts);
		Launcher = new GameLauncher(Probe, Starter);

		var factory = new ProjectSessionViewModelFactory(Studios, Preparation, LauncherUpdates, pages ?? [new EmptySessionPageFactory()], new ImmediateDispatcher(), Launcher, Starter, Prompts, StatusBar, Text);

		Switcher = new SwitcherViewModel(Text, Recents, new RecentProjectSummaryReader(EngineCatalog.BuiltIn), Shortcuts);
		TitleBar = new TitleBarViewModel(Switcher, new CommandCenterViewModel(Text, Shortcuts, Recents, new RecentProjectSummaryReader(EngineCatalog.BuiltIn)), Starter, Prompts, Text, Shortcuts);
		StartPage = new StartPageViewModel(Recents, new RecentProjectSummaryReader(EngineCatalog.BuiltIn), Starter, StatusBar, Prompts, Text, new ImmediateDispatcher(), Clock);
		StartPageHost = new StartPageHostViewModel(StartPage);
		RenameFlow = new ProjectRenameFlow(Dialogs, new ProjectRenamer(), Manager, Recents, new RecentProjectSummaryReader(EngineCatalog.BuiltIn), Prompts, StatusBar, Text);
		Shell = new ShellViewModel(Manager, Recents, factory, Dialogs, Prompts, Text, Host, TitleBar, Sidebar, StatusBar, Shortcuts, new ExternalChangeReview(Questions, StatusBar, Text), RenameFlow, StartPageHost);
	}

	public FixtureWorkspace Workspace { get; }

	public ProjectLockService Locks { get; } = new();

	public RecentProjectsStore Recents { get; }

	public ProjectSessionManager Manager { get; }

	public GameLauncher Launcher { get; }

	public StatusBarViewModel StatusBar { get; }

	public SwitcherViewModel Switcher { get; }

	public TitleBarViewModel TitleBar { get; }

	public ShellViewModel Shell { get; }

	public ProjectRenameFlow RenameFlow { get; }

	public StartPageViewModel StartPage { get; }

	public StartPageHostViewModel StartPageHost { get; }

	/// <summary>The clock of the start page; a test sets the time.</summary>
	public FakeClock Clock { get; } = new();

	public SidebarViewModel Sidebar { get; }

	public IdeSettingsStore Settings { get; }

	public CodeEditorWorkflow CodeEditor { get; }

	public FakeVsCodeLocator VsCode { get; } = new();

	public FakeShellQuestions Questions { get; } = new();

	public RecordingPrompts Prompts { get; } = new();

	public FakeDialogService Dialogs { get; } = new();

	public FakeStudioFactory Studios { get; } = new();

	public FakeApplicationHost Host { get; } = new();

	public FakePreparation Preparation { get; } = new();

	public FakeLauncherUpdater LauncherUpdates { get; } = new();

	public FakeProgramStarter Starter { get; } = new();

	public FakeGameProbe Probe { get; } = new();

	public InMemoryShortcutBindings Shortcuts { get; } = new();

	public KeyLocalizer Text { get; } = new();

	public string CreateProject(string name, string engineId = EngineIds.Trle)
		=> Workspace.CreateProject(engineId, name: name).TrprojPath;

	public async Task<ProjectSessionViewModel> OpenAsync(string name, string engineId = EngineIds.Trle)
	{
		ShellOpenOutcome outcome = await Shell.OpenProjectAsync(CreateProject(name, engineId));

		Assert.IsTrue(outcome.IsOpen, outcome.Status.ToString());

		return outcome.Session ?? throw new AssertFailedException("No session.");
	}

	public void Dispose()
	{
		Manager.DisposeAsync().AsTask().GetAwaiter().GetResult();
		Workspace.Dispose();
	}
}
