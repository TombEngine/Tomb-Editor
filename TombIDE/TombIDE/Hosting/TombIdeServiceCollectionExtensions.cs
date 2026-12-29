using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Nickelony.Toolkit.AsyncCoordination.Threading;
using Nickelony.Toolkit.AsyncCoordination.Wpf;
using Nickelony.Toolkit.Localization;
using Nickelony.Toolkit.QuickPick;
using Nickelony.Toolkit.Settings.QuickPick;
using Nickelony.Toolkit.Subprocess;
using NLog.Extensions.Logging;
using System;
using System.IO;
using TombIDE.Core;
using TombIDE.Core.Build;
using TombIDE.Core.CodeEditors;
using TombIDE.Core.EnginePackages;
using TombIDE.Core.EngineUpdate;
using TombIDE.Core.Engines;
using TombIDE.Core.Extraction;
using TombIDE.Core.Game;
using TombIDE.Core.Launching;
using TombIDE.Core.LevelManager;
using TombIDE.Core.PluginManager;
using TombIDE.Core.Processes;
using TombIDE.Core.ProjectSetup;
using TombIDE.Core.Projects;
using TombIDE.Core.Publish;
using TombIDE.Core.Recents;
using TombIDE.Core.Sessions;
using TombIDE.Core.Settings;
using TombIDE.Core.Updates;
using TombIDE.Core.Utilities;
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
using TombIDE.Presentation.Shell.Studio;
using TombIDE.Presentation.Shell.Switcher;
using TombIDE.Presentation.Shell.Updates;
using TombIDE.Presentation.StartPage;
using TombIDE.ScriptingStudio.Composition;
using TombIDE.ScriptingStudio.Shortcuts;
using TombIDE.Views;
using TombLib.Extensions.Hosting;
using TombLib.Utils;
using TombLib.Workbench.Commands;
using TombLib.Workbench.DependencyInjection;
using TombLib.Workbench.Dialogs;
using TombLib.Workbench.Keys;
using TombLib.Workbench.Wpf.DependencyInjection;
using TombLib.Workbench.Wpf.Dialogs;
using TombLib.WPF.Services.Abstract;

namespace TombIDE.Hosting;

/// <summary>
/// The composition of the new TombIDE: the services of Core, the view models of the shell, and the windows. A plain <see cref="ServiceCollection"/> on top of the
/// one that <c>WPFInitializer</c> makes (the dialogs, the message box and the localization service of the other applications), because the app needs no host: it has no
/// configuration system, no background services and no logging pipeline beyond NLog.
/// </summary>
/// <remarks>
/// A slice adds its services in one call here and its view models in the shell; nothing resolves a service by hand except the composition boundaries of <c>Program</c>.
/// </remarks>
public static class TombIdeServiceCollectionExtensions
{
	/// <summary>
	/// Registers everything that TombIDE has on top of the services of <see cref="ShellApplication.Initialize"/>, for the program and for the test that builds its container.
	/// </summary>
	/// <param name="services">The service collection.</param>
	/// <param name="environment">Where this run of the IDE is.</param>
	/// <param name="settings">The settings store of the program, which it read before the application existed.</param>
	/// <returns>The service collection.</returns>
	public static IServiceCollection AddTombIde(this IServiceCollection services, AppEnvironment environment, IIdeSettingsStore settings)
	{
		// The studio factory is registered before the shell, which adds its default (no studio) only when none is there. The commands of an agent use the services of both.
		_ = services.AddTombIdeCore(environment).AddTombIdeStudio(environment).AddTombIdeShell(environment).AddTombIdeExtensions(environment).AddTombIdeAgent();

		return services.Replace(ServiceDescriptor.Singleton(settings));
	}

	/// <summary>
	/// Registers the services of Core. Every service takes the session or the project as input, so all of them are singletons that share one write gate.
	/// </summary>
	/// <param name="services">The service collection.</param>
	/// <param name="environment">Where this run of the IDE is.</param>
	/// <returns>The service collection.</returns>
	public static IServiceCollection AddTombIdeCore(this IServiceCollection services, AppEnvironment environment)
	{
		var resources = IdeResources.FromProgramDirectory(environment.ProgramDirectory);

		services.AddSingleton(environment);
		services.AddSingleton(resources);
		services.AddSingleton<IEngineCatalog>(EngineCatalog.BuiltIn);
		services.AddSingleton<IEngineQuirkProvider, EngineQuirkProvider>();
		services.AddSingleton<IArchiveExtractor, ToolkitArchiveExtractor>();
		services.AddSingleton<IFolderRecycler, ShellFolderRecycler>();
		services.AddSingleton<IProcessRunner>(_ => new ProcessRunner());
		services.AddSingleton<IProgramStarter, ProgramStarter>();
		services.AddSingleton<IAppUpdater, SuiteAppUpdater>();
		services.AddSingleton<IVsCodeLocator, VsCodeLocator>();
		services.AddSingleton<IIdeSettingsStore>(_ => new IdeSettingsStore(environment.ConfigDirectory));
		services.AddSingleton(SuiteTools.FromProgramDirectory(environment.ProgramDirectory));
		services.AddSingleton<IGameProcessProbe, GameProcessProbe>();
		services.AddSingleton<IInstalledVersionSource, InstalledVersionSource>();

		// The projects: one write gate for all of the services that change a project file, one lock service, one manager.
		services.AddSingleton<IProjectOpener, ProjectOpener>();
		services.AddSingleton<IProjectLockService, ProjectLockService>();
		services.AddSingleton<IProjectNoticeStore, ProjectNoticeStore>();
		services.AddSingleton<IProjectDocumentWriter, ProjectDocumentWriter>();
		services.AddSingleton<IProjectSessionManager, ProjectSessionManager>();
		services.AddSingleton<IRecentProjectsStore>(_ => new RecentProjectsStore(environment.ConfigDirectory));
		services.AddSingleton<IRecentProjectSummaryReader, RecentProjectSummaryReader>();
		services.AddSingleton<GameRuns>();
		services.AddSingleton<IGameLauncher, GameLauncher>();
		services.AddSingleton<IGameStopper, GameStopper>();
		services.AddSingleton<ILauncherFiles, WindowsLauncherFiles>();
		services.AddSingleton<IShellChangeNotifier, WindowsShellChangeNotifier>();
		services.AddSingleton<ILauncherUpdater, LauncherUpdater>();
		services.AddSingleton<IProjectRenamer, ProjectRenamer>();
		services.AddSingleton<ProjectFolderService>();
		services.AddSingleton<IProjectCreator, ProjectCreator>();

		// The engine packages: the ones that ship with the IDE, the ones that the user installed from files (a folder of the configuration), and the remote source, which lists no packages in this version.
		services.AddSingleton(provider => new InstalledPackageSource(provider.GetRequiredService<IEngineCatalog>(), Path.Combine(environment.ConfigDirectory, "EnginePackages")));
		services.AddSingleton<IEnginePackageCatalog>(provider => new EnginePackageCatalog(
			provider.GetRequiredService<IEngineCatalog>(),
			new BundledPackageSource(provider.GetRequiredService<IEngineCatalog>(), resources.PresetsDirectory),
			provider.GetRequiredService<InstalledPackageSource>(),
			new DeferredRemotePackageSource()));
		services.AddSingleton<IProjectImporter, ProjectImporter>();

		// The levels, the plugins, the build, the engine update and the publish.
		services.AddSingleton<ILevelCreator, LevelCreator>();
		services.AddSingleton<ILevelImporter, LevelImporter>();
		services.AddSingleton<ILevelFolderScanner, LevelFolderScanner>();
		services.AddSingleton<ILevelList, LevelListService>();
		services.AddSingleton<ILevelRenamer, LevelRenamer>();
		services.AddSingleton(PluginServiceOptions.FromProgramDirectory(environment.ProgramDirectory));
		services.AddSingleton<IPluginService, PluginService>();
		services.AddSingleton(BuildServiceOptions.FromProgramDirectory(environment.ProgramDirectory));
		services.AddSingleton<IBuildService, BuildService>();
		services.AddSingleton<IEngineUpdateService>(provider => new EngineUpdateService(
			provider.GetRequiredService<IEngineCatalog>(),
			provider.GetRequiredService<IArchiveExtractor>(),
			provider.GetRequiredService<IEngineQuirkProvider>(),
			provider.GetRequiredService<IdeResources>(),
			provider.GetRequiredService<IGameProcessProbe>(),
			provider.GetRequiredService<IInstalledVersionSource>()));
		services.AddSingleton<IPublishService, PublishService>();
		services.AddSingleton<ILogCleaner, LogCleaner>();
		services.AddSingleton<IGameLogReader, GameLogReader>();

		// The Game page: the picture files of the game and the slots that name them. The store serializes its own changes, so one is enough.
		services.AddSingleton<IImageDecoder, ImageDecoder>();
		services.AddSingleton<IImageSlotStore, ImageSlotStore>();
		services.AddSingleton<ILauncherIconService, LauncherIconService>();
		services.AddSingleton<ILauncherRenamer, LauncherRenamer>();
		services.AddSingleton<ISplashSettingsStore, SplashSettingsStore>();

		// The packages that an engine update uses: the ones that ship with the IDE and the ones that the user installed from files; an update does not use the remote source.
		services.AddSingleton(provider => new UpdatePackageSource(new BundledPackageSource(provider.GetRequiredService<IEngineCatalog>(), resources.PresetsDirectory), provider.GetRequiredService<InstalledPackageSource>()));

		return services;
	}

	/// <summary>
	/// Registers the messenger of the IDE: one strong-reference messenger for the whole run, through which the features tell each other what changed (a session, the content of a studio). Nobody
	/// uses the static default of the toolkit. A recipient registers in its constructor and unregisters when it ends, because a strong messenger keeps it alive until then.
	/// </summary>
	/// <param name="services">The service collection.</param>
	/// <returns>The service collection.</returns>
	/// <remarks>It registers nothing when a messenger is there already, so the composition of the shell and the one of the studio can both ask for it.</remarks>
	public static IServiceCollection AddTombIdeMessenger(this IServiceCollection services)
	{
		services.TryAddSingleton<IMessenger>(static _ => new StrongReferenceMessenger());

		return services;
	}

	/// <summary>
	/// Registers the shell: its view models, the page factories and the window.
	/// </summary>
	/// <param name="services">The service collection.</param>
	/// <param name="environment">Where this run of the IDE is.</param>
	/// <returns>The service collection.</returns>
	/// <remarks>
	/// To add a mode page: write its view model (a <see cref="ShellPageViewModel"/>), its view and a data template that maps the one to the other in
	/// <c>Views/ShellTemplates.xaml</c>, write an <see cref="ISessionPageFactory"/> and register it here. The first factory that is registered makes the page that a new session
	/// starts on. To give the sessions a studio, register an <see cref="ISessionStudioFactory"/> before this call (the default gives none).
	/// </remarks>
	public static IServiceCollection AddTombIdeShell(this IServiceCollection services, AppEnvironment environment)
	{
		services.AddTombIdeMessenger();
		services.AddSingleton<IUiDispatcher>(_ => UiDispatcher.FromCurrent());
		services.AddSingleton(TimeProvider.System);
		services.AddSingleton(_ => ShellLocalization.Create());
		services.AddSingleton<IShellPrompts, WpfShellPrompts>();
		services.AddSingleton<IMessageBoxService>(_ => new WorkbenchMessageBoxService());
		services.AddSingleton<IShellQuestions, WpfShellQuestions>();
		services.AddSingleton<ITextClipboard, WpfTextClipboard>();
		services.AddSingleton<CodeEditorWorkflow>();
		services.AddSingleton<WpfApplicationHost>();
		services.AddSingleton<IApplicationHost>(provider => provider.GetRequiredService<WpfApplicationHost>());
		services.AddSingleton<PluginSetup>();
		services.AddSingleton<IProjectPreparation, EngineProjectPreparation>();
		services.AddSingleton<ExternalChangeReview>();
		services.AddSingleton<ProjectRenameFlow>();

		services.TryAddSingleton<ISessionStudioFactory, NoSessionStudioFactory>();

		// The modes of the sidebar, in its order; the first is the page that a new session starts on.
		services.AddSingleton<LevelManagerServices>();
		services.AddSingleton<ISessionPageFactory, LevelManagerPageFactory>();
		services.AddSingleton<ISessionPageFactory, NewLevelPageFactory>();
		services.AddSingleton<ISessionPageFactory, ImportLevelPageFactory>();
		services.AddSingleton<ISessionPageFactory, UpdateEnginePageFactory>();
		services.AddSingleton<ISessionPageFactory, PublishPageFactory>();
		services.AddSingleton<ISessionPageFactory, ScriptPageFactory>();
		services.AddSingleton<PluginManagerServices>();
		services.AddSingleton<ISessionPageFactory, PluginManagerPageFactory>();
		services.AddSingleton<GameServices>();
		services.AddSingleton<ISessionPageFactory, GamePageFactory>();
		services.AddSingleton<IProjectSessionViewModelFactory, ProjectSessionViewModelFactory>();

		// The regions of the window; the status bar is where the actions of a project report what they did.
		// The shortcuts: the commands of the shell go to the command host of the workbench with their default keys, the key bindings keep the overrides of the
		// user in a file of the configuration folder, and the router feeds the key presses of the window to them.
		services.AddWorkbenchWpf();
		services.AddWorkbenchCommands();
		// The file of the shortcuts is written by every TombIDE that runs on this configuration folder: the store takes a lock around its saves and merges with what the file holds then.
		string shortcutsFile = Path.Combine(environment.ConfigDirectory, "ShellKeyBindings.json");

		services.AddWorkbenchKeyBindings(shortcutsFile, _ => new ShellKeyBindingOverrideStore(shortcutsFile));
		services.AddSingleton<PageKeyFocus>();
		services.AddSingleton<ShellCommandContributor>();
		services.AddSingleton<ICommandContributor>(provider => provider.GetRequiredService<ShellCommandContributor>());
		services.AddSingleton<IKeyBindingContributor>(provider => provider.GetRequiredService<ShellCommandContributor>());
		services.AddSingleton<WpfShortcutBindings>();
		// One shortcut table for Help > Keyboard Shortcuts and the keyboard page of the Studio's Options window; the shell's own parts are read when it opens.
		services.AddSingleton(static provider => new ShellShortcutSources(
			() => provider.GetRequiredService<WorkbenchKeyBindingsFactory>(),
			() => provider.GetRequiredService<ShellViewModel>().Commands,
			() => provider.GetRequiredService<ExtensionCommands>(),
			() => provider.GetService<StudioContainers>(),
			provider.GetRequiredService<ILocalizationService>()));
		services.AddSingleton<IShortcutSourceProvider>(static provider => provider.GetRequiredService<ShellShortcutSources>());
		services.AddLogging(static builder => builder.AddNLog());
		services.AddSingleton<IShortcutEditor, ShortcutEditor>();
		services.AddSingleton<IShortcutTexts>(provider => provider.GetRequiredService<WpfShortcutBindings>());
		services.AddSingleton<IQuickPickRecentStore>(provider => JsonQuickPickRecentStore.Create(Path.Combine(provider.GetRequiredService<AppEnvironment>().ConfigDirectory, "CommandCenterRecents.json")));
		services.AddSingleton<CommandCenterViewModel>();
		services.AddSingleton<SwitcherViewModel>();
		services.AddSingleton<AppUpdateMonitor>();
		services.AddSingleton<TitleBarViewModel>();
		services.AddSingleton<SidebarViewModel>();
		services.AddSingleton<StatusBarViewModel>();
		services.AddSingleton<IShellStatus>(provider => provider.GetRequiredService<StatusBarViewModel>());
		services.AddSingleton(new ShellLogFile(Logging.LogFileName));
		services.AddSingleton(provider => new EngineStatusTracker(
			provider.GetRequiredService<IEngineUpdateService>(),
			provider.GetRequiredService<UpdatePackageSource>(),
			provider.GetRequiredService<IInstalledVersionSource>(),
			provider.GetRequiredService<IProgramStarter>(),
			provider.GetRequiredService<IShellPrompts>(),
			provider.GetRequiredService<IProjectNoticeStore>(),
			provider.GetRequiredService<Localizer>()));

		services.AddSingleton(new NewProjectOptions(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "TombIDE Projects")));
		services.AddTransient<NewProjectViewModel>();
		services.AddSingleton<Func<NewProjectViewModel>>(provider => () => provider.GetRequiredService<NewProjectViewModel>());
		services.AddTransient<ImportProjectViewModel>();
		services.AddSingleton<Func<ImportProjectViewModel>>(provider => () => provider.GetRequiredService<ImportProjectViewModel>());
		services.AddSingleton<StartPageViewModel>();
		services.AddSingleton<StartPageHostViewModel>();
		services.AddSingleton<ShellViewModel>();
		services.AddSingleton<LastProjectTracker>();
		services.AddSingleton<StartupPreferences>();

		services.AddSingleton<ShellWindow>();
		services.AddSingleton<JumpListService>();
		services.AddSingleton<ShellCommandHandler>();

		return services;
	}
}
