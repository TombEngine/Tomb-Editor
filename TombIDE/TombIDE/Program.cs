using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.MessageBox;
using Nickelony.Toolkit.SingleInstance;
using NLog;
using System;
using System.ComponentModel;
using System.Globalization;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using TombIDE.Agent;
using TombIDE.Core;
using TombIDE.Core.Hosting;
using TombIDE.Core.Recents;
using TombIDE.Core.Settings;
using TombIDE.Core.Settings.LegacyImport;
using TombIDE.ExtensionHosting;
using TombIDE.Hosting;
using TombIDE.Presentation.Shell;
using TombIDE.Presentation.Shell.Updates;
using TombIDE.Views;
using TombLib.Extensions.Hosting;
using TombLib.Theming.Wpf;
using TombLib.Updates;
using TombLib.Utils;
using TombLib.WPF;
using TombLib.WPF.Services;
using TombLib.Workbench.AgentBridge;
using TombLib.Workbench.DependencyInjection;
using TombLib.Workbench.Commands;
using TombLib.Workbench.Dialogs;
using TombLib.Workbench.Wpf.Commands;
using TombLib.Workbench.Wpf.Extensions;
using TombLib.Workbench.Wpf.Extensions.Panels;
using TombLib.Workbench.Wpf.Theming;
using Velopack;

namespace TombIDE;

/// <summary>
/// The entry point of the new TombIDE: the command line, the configuration folder, the single instance, the composition of the services, and the main window.
/// </summary>
internal static class Program
{
	private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

	/// <summary>
	/// The entry point.
	/// </summary>
	/// <param name="args">The command line.</param>
	/// <returns>The exit code of the process: 0 for a normal end, 1 when the command line could not be acted on, 2 when the configuration folder is not allowed.</returns>
	[STAThread]
	private static int Main(string[] args)
	{
		// An agent starts this executable with the relay switch (followed by "projects" for the bridge of the shell, alone for the bridges of the studios) and speaks MCP over its standard
		// input and output; no window may be created and no WPF type may load first. The
		// runtime loads the types that a method names when it compiles the method, so the rest of the start is in methods of their own. Nothing before this check may touch the
		// UI libraries.
		if (AgentBridgeRelay.IsRequested(args))
			return AgentBridgeRelay.Run(ProjectAgentRelay.SelectTool(args), SuiteUserData.AgentSettingsFile);

		// Velopack runs its hooks in the main executable (Tomb Editor) only; here it only notes the start.
		SuiteStartup.Configure(VelopackApp.Build(), SuiteApp.TombIDE, args).Run();

		CommandLineOptions options = CommandLineOptions.Parse(args);

		// A relaunch starts the new process while the old one winds down: it waits for the old one to exit before it opens anything, so the two never hold the same files, locks,
		// drafts or log at once.
		_ = ApplicationRelaunch.WaitForPredecessor(options.WaitFor, TimeSpan.FromSeconds(30));

		int exitCode = Run(options, args, out ProcessStartInfo? relaunch);

		// Everything of this process is released here: the windows, the studios, the locks, the log. The new process waits for this one to exit as well.
		StartRelaunch(relaunch);

		return exitCode;
	}

	private static void StartRelaunch(ProcessStartInfo? relaunch)
	{
		try
		{
			_ = ApplicationRelaunch.Start(relaunch);
		}
		catch (Exception exception) when (exception is Win32Exception or InvalidOperationException)
		{
			s_logger.Error(exception, "TombIDE could not be started again.");

			_ = MessageBox.Show(exception.Message, "TombIDE", MessageBoxButton.OK, MessageBoxImage.Error);
		}
	}

	private static int Run(CommandLineOptions options, string[] args, out ProcessStartInfo? relaunch)
	{
		relaunch = null;

		string programDirectory = AppContext.BaseDirectory;
		string configDirectory;

		try
		{
			configDirectory = ConfigFolder.Resolve(options.ConfigDirectory, programDirectory);
		}
		catch (ConfigFolderException exception)
		{
			// No localizer is made yet, so the shell reads the text from the localization of the application, which the files of the program hold.
			_ = AppLocalization.Instance.LoadLanguage("en");
			_ = MessageBox.Show(string.Format(CultureInfo.CurrentCulture, AppLocalization.Instance["TombIDE.Shell.ConfigFolder.IsLegacy"], exception.Folder), "TombIDE", MessageBoxButton.OK, MessageBoxImage.Error);

			return 2;
		}

		// The first start in the folder of the suite copies the settings of the preview (%AppData%\TombIDE\WpfPreview) and the shared theme of an old install. A folder that
		// was named is a test or a second instance and copies nothing.
		if (FolderPaths.IsSame(configDirectory, ConfigFolder.DefaultFolder()))
			SuiteDataMigration.EnsureMigrated(SuiteUserData.TombIDE);

		_ = Directory.CreateDirectory(configDirectory);

		string instanceName = IdeInstance.NameFor(configDirectory);
		var commands = new StartupCommandGate();

		// The first start owns the instance; a later start hands its command line over and ends without a window.
		InstanceStart start = IdeInstance.Start(instanceName, args, commands, out SingleInstanceGate? gate);

		using SingleInstanceGate? ownedGate = gate;

		if (start is InstanceStart.HandedOver)
		{
			if (options.Extensions.Count == 0)
				return 0;

			// The running IDE cannot take an extension in, and two of them never share a configuration folder.
			_ = AppLocalization.Instance.LoadLanguage("en");
			_ = MessageBox.Show(string.Format(CultureInfo.CurrentCulture, AppLocalization.Instance["TombIDE.Shell.Instance.ExtensionNotStarted"], CommandLineOptions.ConfigDirectorySwitch), "TombIDE", MessageBoxButton.OK, MessageBoxImage.Warning);

			return 1;
		}

		if (start is InstanceStart.NoAnswer)
		{
			_ = MessageBox.Show("TombIDE is already running but does not answer.", "TombIDE", MessageBoxButton.OK, MessageBoxImage.Warning);

			return 1;
		}

		var environment = new AppEnvironment(
			programDirectory,
			Environment.ProcessPath ?? Path.Combine(programDirectory, "TombIDE.exe"),
			configDirectory,
			options.ConfigDirectory is null ? null : configDirectory,
			instanceName);

		using var log = new Logging(LogLevel.Info, writeToFile: true, archiveFileCount: Logging.DefaultArchiveCount, initialEvents: []);

		try
		{
			return RunApplication(options, environment, commands, out relaunch);
		}
		catch (Exception exception)
		{
			log.HandleException(exception);

			_ = MessageBox.Show(exception.Message, "TombIDE", MessageBoxButton.OK, MessageBoxImage.Error);

			return 1;
		}
	}

	private static int RunApplication(CommandLineOptions options, AppEnvironment environment, StartupCommandGate commands, out ProcessStartInfo? relaunch)
	{
		relaunch = null;

		Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

		// The settings of the IDE are read once before the application exists (no synchronization context yet, one small file): the theme that the user chose is applied by the first apply, and the
		// same store serves the services of Core afterwards, so there is one reader and writer of the file in this process.
		var settings = new IdeSettingsStore(environment.ConfigDirectory);

		ImportLegacySettings(environment, settings);

		IdeSettings startupSettings = IdeSettingsThemeStore.ReadStored(settings);
		var themeOptions = new AppThemeOptions(new IdeSettingsThemeStore(settings, startupSettings.ColorTheme), GetThemesFolder(environment))
		{
			Suite = CreateSuiteTheme(environment),
			TextRendering = new IdeSettingsTextRenderingStore(new TextRenderingSetting(settings, startupSettings.TextRendering))
		};

		// The application, the theme of DarkUI, the dialogs, the message box and the localization service are made once, for every WPF application of the repository.
		ServiceCollection services = ShellApplication.Initialize(themeOptions, ShellDialogs.Register);

		ServiceProvider provider = services.AddTombIde(environment, settings).BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });
		AppThemeService themes = provider.GetRequiredService<AppThemeService>();

		try
		{
			return RunWindow(provider, options, commands, out relaunch);
		}
		finally
		{
			// The sessions close with their container: every lock is released and every studio is stopped before the process ends. The session manager is asynchronous only, and so are the named
			// layouts that the studios share, which reach the disk here: the message loop is over, so the disposal waits without the context of the UI thread.
			_ = provider.DisposeAtExit();

			// The studios have stopped, so nothing reads the theme service any more.
			themes.Dispose();

			// An update that Check for Updates installs waits for this process to exit.
			SuiteUpdater.ApplyPendingUpdate();
		}
	}

	// The first start in the folder of the suite imports the project list and the settings of the old TombIDE, which the first tool of the suite copied (untouched) into the user data before the
	// old install could be removed. A folder that was named (a test or a second instance) imports nothing. A failure is logged; the import is tried again on the next start.
	private static void ImportLegacySettings(AppEnvironment environment, IdeSettingsStore settings)
	{
		if (!FolderPaths.IsSame(environment.ConfigDirectory, ConfigFolder.DefaultFolder()))
			return;

		// A run with its own user data folder (a test, a trial run) never reads the documents of the user.
		bool isolated = !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(SuiteUserData.EnvironmentVariable));
		string? documents = isolated ? null : Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
		var importer = new LegacyTombIdeImporter(new RecentProjectsStore(environment.ConfigDirectory), settings, environment.ConfigDirectory);

		try
		{
			_ = Task.Run(() => importer.ImportAsync(SuiteDataMigration.GetTombIdeLegacyFolder(SuiteUserData.Root), documents)).GetAwaiter().GetResult();
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			s_logger.Warn(exception, "The settings of the old TombIDE could not be imported now; the next start tries again.");
		}
	}

	// The suite theme is the file in the user data of the suite, which Tomb Editor, Wad Tool and Sound Tool read too. A configuration folder that was
	// named (the switch or the environment variable: a test or a second instance) keeps its own file, so it never changes the theme of the installed tools.
	internal static SuiteThemeOptions CreateSuiteTheme(AppEnvironment environment)
	{
		string file = FolderPaths.IsSame(environment.ConfigDirectory, ConfigFolder.DefaultFolder())
			? SuiteUserData.SuiteThemeFile
			: Path.Combine(environment.ConfigDirectory, SuiteThemeOptions.FileName);

		return new SuiteThemeOptions(file, SuiteThemeOptions.TombIDE);
	}

	// The user themes are the folder that the tools share, as the suite theme is; a configuration folder that was named keeps its own.
	internal static string GetThemesFolder(AppEnvironment environment)
	{
		return FolderPaths.IsSame(environment.ConfigDirectory, ConfigFolder.DefaultFolder())
			? SuiteUserData.ThemesFolder
			: Path.Combine(environment.ConfigDirectory, "Themes");
	}

	private static int RunWindow(ServiceProvider provider, CommandLineOptions options, StartupCommandGate commands, out ProcessStartInfo? relaunch)
	{
		// The composition boundary of TombLib.WPF, which its own services still resolve through.
		ServiceLocator.Configure(provider);

		// The texts of the views: the markup extension of the Toolkit reads this localizer, which the view models read as well.
		var text = provider.GetRequiredService<Nickelony.Toolkit.Localization.Localizer>();

		ShellLocalization.Install(text);

		Application application = Application.Current;

		application.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("pack://application:,,,/TombIDE;component/Views/ShellTemplates.xaml") });
		application.ShutdownMode = ShutdownMode.OnMainWindowClose;

		// An exception that nobody handled is logged and told in one sentence, one box at a time; a task that nobody awaited is logged and does not end the process.
		var errors = new UnexpectedErrorReporter(provider.GetRequiredService<IMessageBoxService>(), text, Logging.LogFileName);

		application.DispatcherUnhandledException += (_, e) =>
		{
			if (!provider.GetRequiredService<ExtensionFaults>().TryHandle(e.Exception))
				_ = errors.ReportAsync(e.Exception);

			e.Handled = true;
		};
		TaskScheduler.UnobservedTaskException += (_, e) =>
		{
			errors.ReportUnobserved(e.Exception);
			e.SetObserved();
		};

		// The extensions start before the command host is made, which takes their commands. A start that handed its command line over has ended before this.
		var extensions = ActivatorUtilities.CreateInstance<ExtensionStartup>(provider);

		extensions.Start([.. options.NoExtensions ? [ExtensionArguments.NoExtensionsSwitch] : Array.Empty<string>(), .. options.Extensions.SelectMany(static folder => new[] { ExtensionArguments.ExtensionSwitch, folder })]);

		var window = provider.GetRequiredService<ShellWindow>();
		var handler = provider.GetRequiredService<ShellCommandHandler>();
		var settingsStore = provider.GetRequiredService<IIdeSettingsStore>();
		var placement = new ShellWindowPlacement();

		// The window opens where it was when it closed, when a screen shows enough of that place; the project in front is remembered from now on (it opens at the next start when the user asked for that).
		_ = ShellWindowPlacement.Restore(window, Task.Run(() => settingsStore.LoadAsync()).GetAwaiter().GetResult().MainWindow, ScreenList.Read());
		placement.Follow(window);

		using LastProjectTracker lastProject = provider.GetRequiredService<LastProjectTracker>();

		application.MainWindow = window;

		// The key bindings load their file of overrides in the background and then attach to the window; until then the shortcuts are the defaults and nothing is bound.
		_ = ShellKeys.StartAsync(provider, window);

		window.ShowExtensionCommands(provider.GetRequiredService<ExtensionsMenu>(), provider.GetRequiredService<CommandHost>(), provider.GetRequiredService<OpenStudios>());
		window.ShowExtensionStatusItems(provider.GetRequiredService<ExtensionStatusBar>(), provider.GetRequiredService<CommandHost>());
		provider.GetRequiredService<MissingProjectExtensions>().Follow();
		_ = provider.GetRequiredService<CommandFailureReporter>();
		errors.Follow(provider.GetRequiredService<CommandHost>());

		window.ContentRendered += (_, _) =>
		{
			OnFirstRender(application, provider, options, commands, handler);
			extensions.ShowFailures();
		};
		extensions.Follow(window);

		// An update that another tool runs asks TombIDE to close its projects (which asks about unsaved work) and exit. The slot stays taken until the
		// process ends, so the update waits for the studios and language servers to stop.
		_ = AcquireCloseSlot(window, provider.GetRequiredService<ShellViewModel>());

		int exitCode = application.Run(window);

		application.Shutdown();

		// The message loop is over, so the writes wait without the context of the UI thread.
		placement.Save(settingsStore);
		lastProject.FlushAsync().GetAwaiter().GetResult();

		relaunch = provider.GetRequiredService<WpfApplicationHost>().PendingRelaunch;

		return exitCode;
	}

	internal static SuiteCloseSlot? AcquireCloseSlot(ShellWindow window, ShellViewModel shell)
	{
		return SuiteCloseSlot.Acquire(SuiteApp.TombIDE, window.Dispatcher, async (_, _) =>
		{
			window.BringToFront();

			// Not the end of the IDE yet: a tool that gave up waiting for the answer lets it stay open.
			if (!await shell.CloseAllAsync())
				return SingleInstanceCloseDecision.Refuse("TombIDE has unsaved work.");

			return SingleInstanceCloseDecision.Agree(exit: () => window.Dispatcher.BeginInvoke(window.Close));
		});
	}

	// The window is on screen: later starts can hand their command lines over, the jump list is written, and the project of the command line opens.
	private static void OnFirstRender(Application application, ServiceProvider provider, CommandLineOptions options, StartupCommandGate commands, ShellCommandHandler handler)
	{
		// The command lines that arrived while the window started are delivered now, in order, and the later ones as they come; the hand-over has been acknowledged already.
		commands.Open(forwarded => application.Dispatcher.InvokeAsync(() => RunCommandAsync(application, handler.HandleAsync(forwarded), exitOnFalse: false)));

		provider.GetRequiredService<JumpListService>().Follow(application);

		// The folder of the user's themes is watched from now on (not while the window starts), so a theme file that is dropped there shows in the list.
		provider.GetRequiredService<AppThemeService>().StartWatching();

		// The automatic check for updates waits a few seconds more, so that it never competes with the start; the title bar shows an update that it finds.
		provider.GetRequiredService<AppUpdateMonitor>().Start();

		// The agent bridge of the projects reads the agent settings of the suite and starts when they say so; it is off by default.
		if (application.MainWindow is { } window)
			provider.GetRequiredService<ProjectAgentController>().Start(window);

		string[] files = [.. options.Files];

		if (files.Length > 0)
			_ = RunCommandAsync(application, OpenStartupFilesAsync(files, handler), exitOnFalse: true);
		else if (options.WaitFor is null)
			_ = RunCommandAsync(application, OpenLastProjectAsync(provider.GetRequiredService<IIdeSettingsStore>(), handler), exitOnFalse: false);
	}

	// With the setting on, the project that was in front when the IDE closed opens instead of the start page. A relaunch (it waits for the old process) shows what it was told to, never this.
	private static async Task<bool> OpenLastProjectAsync(IIdeSettingsStore settings, ShellCommandHandler handler)
		=> await LastProjectTracker.FindProjectToOpenAsync(settings) is not { } file || await handler.HandleAsync([file]);

	private static async Task<bool> OpenStartupFilesAsync(string[] files, ShellCommandHandler handler)
		=> await handler.HandleAsync([Path.GetFullPath(files[0])]);

	// A command that fails is logged and never ends the application; a start whose project file is not a project file ends it, as the old IDE did.
	private static async Task RunCommandAsync(Application application, Task<bool> command, bool exitOnFalse)
	{
		try
		{
			if (!await command && exitOnFalse)
				application.Shutdown(1);
		}
		catch (Exception exception)
		{
			s_logger.Error(exception, "A command line could not be acted on.");
		}
	}
}
