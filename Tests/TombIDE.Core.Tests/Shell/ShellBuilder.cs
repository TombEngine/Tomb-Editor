using CommunityToolkit.Mvvm.Messaging;
using Nickelony.Toolkit.AsyncCoordination.Threading;
using Nickelony.Toolkit.Localization;
using TombIDE.Core;
using TombIDE.Core.EnginePackages;
using TombIDE.Core.EngineUpdate;
using TombIDE.Core.Engines;
using TombIDE.Core.Extraction;
using TombIDE.Core.Game;
using TombIDE.Core.Launching;
using TombIDE.Core.LevelManager;
using TombIDE.Core.PluginManager;
using TombIDE.Core.ProjectSetup;
using TombIDE.Core.Publish;
using TombIDE.Core.Projects;
using TombIDE.Core.Recents;
using TombIDE.Core.Sessions;
using TombIDE.Core.Settings;
using TombIDE.Core.Utilities;
using TombIDE.Core.Tests.Support;
using TombIDE.Fixtures;
using TombIDE.Presentation.EngineUpdate;
using TombIDE.Presentation.Game;
using TombIDE.Presentation.LevelManager;
using TombIDE.Presentation.PluginManager;
using TombIDE.Presentation.ProjectSetup;
using TombIDE.Presentation.Publish;
using TombIDE.Presentation.Rename;
using TombIDE.Presentation.Shell;
using TombIDE.Presentation.Shell.CodeEditors;
using TombIDE.Presentation.Shell.CommandCenter;
using TombIDE.Presentation.Shell.Commands;
using TombIDE.Presentation.Shell.Pages;
using TombIDE.Presentation.Shell.Reload;
using TombIDE.Presentation.Shell.Switcher;
using TombIDE.Presentation.Shell.Updates;
using TombIDE.Presentation.StartPage;
using EngineIds = TombIDE.Fixtures.EngineIds;

namespace TombIDE.Core.Tests.Shell;

/// <summary>
/// A whole shell on fakes: the real session manager and recent projects store on a folder of their own, and the fakes for what starts programs, asks the user and hosts the studio.
/// </summary>
internal sealed class ShellParts : IDisposable
{
	// At once on the calling thread, unless a test runs everything on one thread as the program does (PumpThread).
	private readonly IUiDispatcher _dispatcher;

	public ShellParts()
		: this((Func<ShellParts, IEnumerable<ISessionPageFactory>>?)null)
	{ }

	public ShellParts(IEnumerable<ISessionPageFactory> pages)
		: this(_ => pages)
	{ }

	public ShellParts(Func<ShellParts, IEnumerable<ISessionPageFactory>>? pages, IdeResources? gameResources = null, IUiDispatcher? statusDispatcher = null, TimeProvider? statusTime = null, IUiDispatcher? dispatcher = null)
	{
		_dispatcher = dispatcher ?? new ImmediateDispatcher();
		GameResources = gameResources;
		Workspace = new FixtureWorkspace();
		Recents = new RecentProjectsStore(Path.Combine(Workspace.Root, "config"));
		Manager = new ProjectSessionManager(new ProjectOpener(EngineCatalog.BuiltIn), Locks, Documents);
		StatusBar = new StatusBarViewModel(Text, EngineStatus, statusDispatcher ?? _dispatcher, statusTime);
		Settings = new IdeSettingsStore(Path.Combine(Workspace.Root, "config"));
		Updates = new AppUpdateMonitor(Updater, Settings, UpdateClock);
		CodeEditor = new CodeEditorWorkflow(VsCode, Settings, Questions, Prompts, Dialogs, Starter, Text);
		Sidebar = new SidebarViewModel(Text, Settings, new SuiteTools([]), Starter, CodeEditor, Dialogs, Prompts);
		Launcher = new GameLauncher(Probe, Starter);

		var factory = new ProjectSessionViewModelFactory(Studios, Preparation, LauncherUpdates, pages?.Invoke(this) ?? [new EmptySessionPageFactory()], _dispatcher, Launcher, Starter, Prompts, StatusBar, Text, Messenger);

		Switcher = new SwitcherViewModel(Text, Recents, new RecentProjectSummaryReader(EngineCatalog.BuiltIn), Shortcuts, _dispatcher);
		TitleBar = new TitleBarViewModel(Switcher, new CommandCenterViewModel(Text, Shortcuts, Recents, new RecentProjectSummaryReader(EngineCatalog.BuiltIn)), Starter, Prompts, Text, Shortcuts, Updater, Updates);
		StartPage = new StartPageViewModel(Recents, new RecentProjectSummaryReader(EngineCatalog.BuiltIn), Starter, StatusBar, Prompts, Text, _dispatcher, Clock);
		StartPageHost = new StartPageHostViewModel(StartPage, CreateNewProjectPage, CreateImportProjectPage);
		RenameFlow = new ProjectRenameFlow(Dialogs, new ProjectRenamer(), Manager, Recents, new RecentProjectSummaryReader(EngineCatalog.BuiltIn), Prompts, StatusBar, Text);
		Shell = new ShellViewModel(Manager, Recents, factory, Dialogs, Prompts, Text, Host, TitleBar, Sidebar, StatusBar, Shortcuts, Extensions, new ExternalChangeReview(Questions, StatusBar, Text), RenameFlow, StartPageHost);
	}

	public FixtureWorkspace Workspace { get; }

	/// <summary>The messenger of the IDE as the shell has it: one for the whole shell, as the composition makes it, and nothing registered from a test before it.</summary>
	public IMessenger Messenger { get; } = new StrongReferenceMessenger();

	/// <summary>What the pages of the Level Manager need: the real services of Core over the project of a session, and the fakes of the shell.</summary>
	public LevelManagerServices LevelServices => _levelServices ??= new LevelManagerServices(
		new LevelListService(Recycler, Documents),
		new LevelCreator(Documents),
		new LevelImporter(Documents),
		new LevelFolderScanner(Documents),
		new LevelRenamer(Documents),
		Builder,
		Publisher,
		new LogCleaner(Recycler),
		EngineStatus,
		new ShellLogFile(Path.Combine(Workspace.Root, "TombIDELog.txt")),
		Starter,
		new SuiteTools([Path.Combine(Workspace.Root, "ide", "TombEditor.exe"), Path.Combine(Workspace.Root, "ide", "WadTool.exe")]),
		Dialogs,
		Prompts,
		StatusBar,
		_dispatcher,
		Shortcuts,
		Settings,
		Text);

	/// <summary>The plugin service of the Plugin Manager: the real one over the folders of the workspace (<c>ide/NGC</c> and <c>ide/TRNG Plugins</c>), unless a test puts another in its place.</summary>
	public SwitchablePluginService Plugins => _plugins ??= new SwitchablePluginService(
		new PluginService(new ToolkitArchiveExtractor(), Recycler, new PluginServiceOptions(Path.Combine(Workspace.Root, "ide", "NGC"), Path.Combine(Workspace.Root, "ide", "TRNG Plugins"))));

	private SwitchablePluginService? _plugins;

	/// <summary>The dispatcher of the Plugin Manager: at once on the calling thread, unless a test that shows the page puts the dispatcher of its window in its place.</summary>
	public SwitchableDispatcher PluginDispatcher { get; } = new();

	/// <summary>What the Plugin Manager needs: the plugin service, and the fakes of the shell.</summary>
	public PluginManagerServices PluginServices => _pluginServices ??= new PluginManagerServices(
		Plugins,
		Starter,
		Dialogs,
		Prompts,
		StatusBar,
		PluginDispatcher,
		Shortcuts,
		Text);

	private PluginManagerServices? _pluginServices;

	/// <summary>The folders of the program that the Game page reads the default pictures and icons from: the ones of the fake installation, unless a test of the page gives its generated templates.</summary>
	public IdeResources? GameResources { get; }

	/// <summary>The dispatcher of the Game page: at once on the calling thread, which writes <c>splash.xml</c> as soon as a setting changes, unless a test puts another in its place.</summary>
	public SwitchableDispatcher GameDispatcher { get; } = new();

	/// <summary>What the page put on the clipboard.</summary>
	public FakeTextClipboard Clipboard { get; } = new();

	/// <summary>What the Game page needs: the real services of Core over the project of a session, and the fakes of the shell.</summary>
	public GameServices GameServices => _gameServices ??= new GameServices(
		new ImageSlotStore(GameResources ?? Installation.Resources, Recycler),
		new LauncherIconService(GameResources ?? Installation.Resources),
		new LauncherRenamer(),
		new SplashSettingsStore(),
		Launcher,
		new GameLogReader(new LogCleaner(Recycler)),
		new ProjectFolderService(Documents),
		Starter,
		Dialogs,
		Prompts,
		StatusBar,
		GameDispatcher,
		Shortcuts,
		Clipboard,
		Settings,
		Text);

	private GameServices? _gameServices;

	/// <summary>The pages of the modes with the real Level Manager, in the order of the sidebar.</summary>
	public ISessionPageFactory[] StandardPages()
		=> [new LevelManagerPageFactory(LevelServices), new NewLevelPageFactory(LevelServices), new ImportLevelPageFactory(LevelServices), new UpdateEnginePageFactory(LevelServices), new PublishPageFactory(LevelServices), new ScriptPageFactory(Text), new PluginManagerPageFactory(PluginServices), new GamePageFactory(GameServices)];

	/// <summary>The write gate that the level services of the test share with the session manager.</summary>
	public ProjectDocumentWriter Documents { get; } = new(EngineCatalog.BuiltIn);

	/// <summary>Moves a removed level folder into a folder of the test instead of the recycle bin of the user.</summary>
	public FakeRecycler Recycler { get; } = new();

	private LevelManagerServices? _levelServices;

	/// <summary>Updates the engine without the files of an engine: it reports what the test scripts.</summary>
	public FakeEngineUpdates EngineUpdates { get; } = new();

	/// <summary>Keeps the notices that the user hid in a project, in the state folder of the project: the real store.</summary>
	public ProjectNoticeStore Notices { get; } = new();

	/// <summary>The state of the engine of each project, over the fake update service.</summary>
	public EngineStatusTracker EngineStatus => _engineStatus ??= new EngineStatusTracker(EngineUpdates, new EmptyPackageSource(), new InstalledVersionSource(), Starter, Prompts, Notices, Text);

	private EngineStatusTracker? _engineStatus;

	/// <summary>Writes the archive of the Publish page: the real service, unless a test gives another one before the pages are made.</summary>
	public SwitchablePublishService Publisher { get; } = new();

	/// <summary>Builds the levels without the level editor: it reports what the test scripts.</summary>
	public FakeBuildService Builder { get; } = new();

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

	/// <summary>The folder with the packages that ship with the IDE, in the workspace of the test; it is empty until a test puts packages in it.</summary>
	public string PresetsDirectory => Path.Combine(Workspace.Root, "ide", "Presets");

	/// <summary>The folder of the packages that the user installed from files.</summary>
	public string InstalledPackagesDirectory => Path.Combine(Workspace.Root, "config", "EnginePackages");

	/// <summary>The packages that the user installed from files.</summary>
	public InstalledPackageSource InstalledPackages => new(EngineCatalog.BuiltIn, InstalledPackagesDirectory);

	/// <summary>The remote source of the packages, which a test switches on and off.</summary>
	public FakeRemoteSource Remote { get; } = new();

	/// <summary>The installation of the IDE in the workspace: the resources that a new project is made of, and the packages of the fixture engines.</summary>
	public FakeInstallation Installation => _installation ??= FakeInstallation.Create(Workspace);

	/// <summary>The packages as the New Project page sees them.</summary>
	public EnginePackageCatalog PackageCatalog => new(EngineCatalog.BuiltIn, new BundledPackageSource(EngineCatalog.BuiltIn, PresetsDirectory), InstalledPackages, Remote);

	/// <summary>Where the New Project page offers to make projects.</summary>
	public string ProjectsFolder => Path.Combine(Workspace.Root, "new projects");

	/// <summary>Creates the projects of the New Project page: the real creator over the installation of the workspace, unless a test gives another one.</summary>
	public IProjectCreator? Creator { get; set; }

	/// <summary>Imports the projects of the Import Project page: the real importer, unless a test gives another one.</summary>
	public IProjectImporter? Importer { get; set; }

	/// <summary>The page that imports a game folder.</summary>
	public ImportProjectViewModel CreateImportProjectPage()
		=> new(Importer ?? new ProjectImporter(EngineCatalog.BuiltIn), EngineCatalog.BuiltIn, PackageCatalog, Dialogs, Prompts, StatusBar, _dispatcher, Text, Shortcuts);

	/// <summary>The page that creates a project.</summary>
	public NewProjectViewModel CreateNewProjectPage()
		=> new(
			PackageCatalog,
			Creator ?? new ProjectCreator(EngineCatalog.BuiltIn, new ToolkitArchiveExtractor(), new EngineQuirkProvider(), Installation.Resources),
			Dialogs,
			Prompts,
			StatusBar,
			Starter,
			_dispatcher,
			Text,
			Shortcuts,
			new NewProjectOptions(ProjectsFolder));

	/// <summary>
	/// Puts the package of an engine in the folder of the packages that ship with the IDE, or, for an engine whose package is downloaded separately, in the folder of the
	/// packages that the user installed from files.
	/// </summary>
	public void ShipPackage(string engineId)
	{
		InstallLayout install = EngineCatalog.BuiltIn.Get(engineId).Install;
		string folder = install.DownloadedSeparately ? InstalledPackagesDirectory : PresetsDirectory;
		string path = Path.Combine(folder, install.DownloadedSeparately ? engineId + "-1.0.0.zip" : install.PresetArchive);

		_ = Directory.CreateDirectory(folder);

		File.Copy(Installation.BuildPackage(engineId), path, overwrite: true);
	}

	private FakeInstallation? _installation;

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

	public FakeStudioFactory Studios => _studios ??= new FakeStudioFactory(Messenger);

	private FakeStudioFactory? _studios;

	public FakeApplicationHost Host { get; } = new();

	public FakePreparation Preparation { get; } = new();

	public FakeLauncherUpdater LauncherUpdates { get; } = new();

	public FakeProgramStarter Starter { get; } = new();

	public FakeAppUpdater Updater { get; } = new();

	/// <summary>The clock of the automatic check for updates: a test fires its waits by hand.</summary>
	public ManualTimer UpdateClock { get; } = new();

	public AppUpdateMonitor Updates { get; }

	public FakeGameProbe Probe { get; } = new();

	public InMemoryShortcutBindings Shortcuts { get; } = new();

	/// <summary>Who asked for the dialog of the extensions.</summary>
	public FakeExtensionsEditor Extensions { get; } = new();

	public Localizer Text { get; } = EchoLocalizer.Create();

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
		Updates.Dispose();
		Manager.DisposeAsync().AsTask().GetAwaiter().GetResult();
		Workspace.Dispose();
	}
}

/// <summary>Finds the page of a session as the type that a test expects, so that a test needs no cast and no null-forgiving operator.</summary>
internal static class SessionPages
{
	/// <summary>The page that the factory of the session keeps for the id.</summary>
	public static T PageOf<T>(this ProjectSessionViewModel session, string pageId)
		where T : ShellPageViewModel
		=> session.GetPage(pageId) as T ?? throw new AssertFailedException("The session has no " + pageId + " page of the type " + typeof(T).Name + ".");

	/// <summary>The page that the session shows now.</summary>
	public static T CurrentPageAs<T>(this ProjectSessionViewModel session)
		where T : ShellPageViewModel
		=> session.CurrentPage as T ?? throw new AssertFailedException("The page in front is not a " + typeof(T).Name + ".");
}

/// <summary>Waits for the work of the lists that follow a project, which runs on pool threads, by its real completion tasks and not by a time.</summary>
internal static class SettleExtensions
{
	/// <summary>Waits until the newest look for the launcher of the session is done (a look that a change started meanwhile is waited for too).</summary>
	public static async Task SettledAsync(this ProjectSessionViewModel session)
	{
		Task task;

		do
		{
			task = session.LauncherReady;

			await task;
		}
		while (!ReferenceEquals(task, session.LauncherReady));
	}

	/// <summary>Waits until the newest read of the rows of the start page is shown.</summary>
	public static async Task SettledAsync(this StartPageViewModel page)
	{
		Task task;

		do
		{
			task = page.Refreshed;

			await task;
		}
		while (!ReferenceEquals(task, page.Refreshed));
	}

	/// <summary>Waits until the newest read of the recent projects of the list of the logo button is shown.</summary>
	public static async Task SettledAsync(this SwitcherViewModel switcher)
	{
		Task task;

		do
		{
			task = switcher.RecentsRefreshed;

			await task;
		}
		while (!ReferenceEquals(task, switcher.RecentsRefreshed));
	}
}
