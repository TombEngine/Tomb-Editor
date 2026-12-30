#nullable enable

using DarkUI.WPF;
using Microsoft.Extensions.DependencyInjection;
using NLog;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using TombEditor.BatchBuild;
using TombEditor.Commands;
using TombEditor.Composition;
using TombEditor.Features.Dialogs;
using TombEditor.LevelFiles;
using TombEditor.Settings;
using TombLib.Extensions.Hosting;
using TombLib.LevelData;
using TombLib.NG;
using TombLib.Services;
using TombLib.Theming.Wpf;
using TombLib.Updates;
using TombLib.Utils;
using TombLib.Wad.Catalog;
using TombLib.Workbench.DependencyInjection;
using TombLib.Workbench.Settings;
using TombLib.Workbench.Wpf.Theming;
using TombLib.Workbench.Wpf.Extensions;
using TombLib.Workbench.Wpf.Extensions.Panels;
using TombLib.WPF;
using TombLib.WPF.Services;
using TombLib.WPF.Services.Abstract;
using Velopack;

namespace TombEditor;

public static class Program
{
    // The name of the single-instance mutex, which every version of the editor uses.
    private const string InstanceMutexName = "{84867F76-232B-442B-9B10-DC72C8288839}";

    // A batch build writes a log of its own: TombIDE starts one for every build, and each would push the logs of the editor out of the few old ones that are kept.
    private const string BatchLogFileName = "TombEditorBatchLog.txt";

    // A debug build checks the container when it is built (every service that is made by its constructor finds what the constructor takes) and when a service is resolved (no
    // state of a level session comes from the root of the container, where it would outlive its level).
#if DEBUG
    private const bool ValidateServices = true;
#else
    private const bool ValidateServices = false;
#endif

    [DllImport("user32.dll")]
    private static extern bool SetProcessDpiAwarenessContext(IntPtr dpiContext);

    [STAThread]
    public static void Main(string[] args)
    {
        // Velopack runs its install, update and uninstall hooks here and ends the process; every other start goes on.
        SuiteStartup.Configure(VelopackApp.Build(), SuiteApp.TombEditor, args).Run();
        UserSettingsMigration.CopyLatestWhenMissing();

        SetProcessDpiAwarenessContext(new IntPtr(-4));
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

        ExtensionArguments extensionArguments = ExtensionArguments.Parse(args);
        string? startFile = GetStartFile(extensionArguments.Rest);
        string? batchFile = BatchBuildCommand.FindListFile(args);
        bool doBatchCompile = batchFile is not null;

        // A batch build has no window and takes no files, so it does not count as the running editor and never makes the mutex.
        using Mutex? instanceMutex = doBatchCompile ? null : new Mutex(false, InstanceMutexName);
        bool ownsInstance = instanceMutex is not null && SingleInstanceManagement.TryOwn(instanceMutex, TimeSpan.Zero);

        var batchReport = doBatchCompile ? BatchReport.ForStandardOutput() : null;

        // The standard output belongs to the report: the console log and the compiler's own console output go nowhere.
        if (batchReport is not null)
            Console.SetOut(TextWriter.Null);

        var exitCode = BatchExitCode.Success;
        var initialEvents = new List<LogEventInfo>();
        // The settings live in their own files beside the old XML configuration, in the folder of Tomb Editor in the user data of the suite. The first start imports
        // the XML once and leaves it as it is.
        var settingsFiles = TombEditorSettingsFiles.ForUser();
        using var settingsHost = StartSettings(settingsFiles, initialEvents);
        using var settingsWatcher = new SettingsFileWatcher(settingsHost, settingsFiles, PostToApplication);
        string legacyConfigurationFile = settingsFiles.LegacyConfigurationFile;

        // The keys of the XML configuration move to the file of the key bindings once. From here on that file is the only store of the keys: nothing reads or writes
        // UI_Hotkeys any more, and the XML stays as it is, so that an older version finds its keys.
        var lostKeys = new List<LostHotkey>();

        if (!doBatchCompile)
            HotkeyMigrationStartup.RunWhenMissing(legacyConfigurationFile, TombEditorUserData.KeyBindingsFile, KeyboardLayoutDetector.KeyboardLayout, Hotkey.FriendlyKeyNameTable, initialEvents, lostKeys);

        // A combo box or a number box takes the wheel while the pointer is over it, focused or not.
        WheelBehavior.RequireFocus = false;

        // The choice lives in the settings (empty for the built-in Dark theme): a switch of the picker sets the id.
        ISettings settings = settingsHost.Settings;
        var themeStore = ThemeSelectionStore.FromDelegates(
            () => settings.Get(ThemeSettings.ColorTheme) is { Length: > 0 } id ? id : null,
            (id, _) => new ValueTask(settings.SetAsync(ThemeSettings.ColorTheme, id)));

        // The bridge of the Toolkit controls (the command palette) is registered before the stored theme is applied, so the startup is one swap of the palette and the first open of the palette changes no theme.
        var services = WPFInitializer.InitializeWPF(
            new AppThemeOptions(themeStore, SuiteUserData.ThemesFolder) { Suite = new SuiteThemeOptions(SuiteUserData.SuiteThemeFile, SuiteThemeOptions.TombEditor) },
            EditorDialogCatalog.Register,
            NickelonyThemeBridge.EnsureRegistered);
        services.AddTombEditorDialogServices(
            () => ViewColorScheme.Read(settings),
            scheme => _ = ViewColorScheme.SaveCustomColors(settings, scheme.CustomColors),
            new SettingsWindowPlacementStore(settings));

        services.AddSingleton(settingsHost);
        services.AddTombEditor();

        ServiceProvider provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = ValidateServices, ValidateOnBuild = ValidateServices });

        ServiceLocator.Configure(provider);

        // The editor that runs already cannot take an extension in, so one of the command line gets a window of its own.
        bool runs = doBatchCompile || ownsInstance || args.Contains(SingleInstanceManagement.NewWindowSwitch) || extensionArguments.Folders.Count > 0 || settings.Get(GeneralSettings.AllowMultipleInstances);
        bool answered = true;

        if (!runs && instanceMutex is not null)
        {
            answered = SingleInstanceManagement.TryHandOver(instanceMutex, () => HandOver(startFile), TimeSpan.FromSeconds(10), out ownsInstance);
            runs = ownsInstance;
        }

        if (runs)
        {
            using var log = new Logging(LogLevel.FromString(settings.Get(GeneralSettings.LogMinimumLevel)), settings.Get(GeneralSettings.LogWriteToFile), settings.Get(GeneralSettings.LogArchiveCount), initialEvents,
                doBatchCompile ? BatchLogFileName : null);
            var application = Application.Current ?? throw new InvalidOperationException("WPF initialization did not create an application.");
            var messages = ServiceLocator.ResolveService<IMessageService>();
            ConfigureExceptionHandling(application, log, messages, batchReport, provider);
            var synchronizationContext = new DispatcherSynchronizationContext(application.Dispatcher);
            SynchronizationContext.SetSynchronizationContext(synchronizationContext);
            LoadCatalogs(log, messages, batchReport);

            var start = provider.GetRequiredService<EditorStart>();

            start.Start(synchronizationContext, Level.CreateSimpleLevel(settings.Get(GeneralSettings.DefaultGameVersion)));

            try
            {
                start.Follow(settingsWatcher);
                provider.GetRequiredService<LevelAutoSave>().Start();

                if (batchFile is not null && batchReport is not null)
                {
                    start.AddNodeCatalogs(extensionsRun: false);

                    // An update waits until the build ends.
                    _ = SuiteCloseSlot.AcquireBusy(SuiteApp.TombEditor, "Tomb Editor is building levels.");
                    exitCode = BatchBuildCommand.Run(batchFile, batchReport, ActivatorUtilities.CreateInstance<EditorLevelBuilder>(provider), pumpDispatcher: true);
                }
                else
                {
                    RunEditor(application, provider, start, settings, args, startFile, log, messages, lostKeys);
                    FlushSettings(settingsHost);
                }
            }
            finally
            {
                start.Stop();
            }

            // The level files are watched no longer; the services end, the autosave among them, before the log says that the program exited.
            EndServices(provider);
        }
        else if (!answered)
        {
            MessageBox.Show("Tomb Editor is already running but does not answer.", "Tomb Editor", MessageBoxButton.OK, MessageBoxImage.Warning);
        }

        // An update that Help, Check for Updates installs waits for this process to exit.
        SuiteUpdater.ApplyPendingUpdate();

        if (ownsInstance)
            instanceMutex?.ReleaseMutex();

        // The device manager's native foreground thread outlives the application dispatcher.
        Environment.Exit((int)exitCode);
    }

    // Gives the level to the running editor, or only brings that editor to the front.
    private static bool HandOver(string? startFile)
    {
        using var current = Process.GetCurrentProcess();

        return startFile is not null && SingleInstanceManagement.Send(current, [".prj2"], startFile) || SingleInstanceManagement.Bump(current);
    }

    // Runs an action on the thread of the application, later when the caller is on another thread, at once when there is no application yet or the caller is on its thread.
    private static void PostToApplication(Action action)
    {
        Dispatcher? dispatcher = Application.Current?.Dispatcher;

        if (dispatcher is null || dispatcher.CheckAccess())
            action();
        else
            dispatcher.BeginInvoke(action, DispatcherPriority.Background);
    }

    // The container ends before the process does, and the level session closes with it. The themes are not a service of the container (WPFInitializer made them for it), so they
    // end after it, with the watcher of the themes folder. A start that hands its file to the running instance, or brings that instance forward, resolves no service and has nothing to end.
    private static void EndServices(ServiceProvider provider)
    {
        var themes = provider.GetService<AppThemeService>();

        _ = provider.DisposeAtExit();
        themes?.Dispose();
    }

    // The settings are read before the logging is set up, so what the import of the old configuration reports goes to the list of the early events. The first start
    // fills the folder from an old install (SuiteDataMigration). The recent files of earlier versions lived in the application settings, and they are imported with
    // the old configuration.
    private static TombEditorSettingsHost StartSettings(TombEditorSettingsFiles files, List<LogEventInfo> initialEvents)
    {
        SuiteDataMigration.EnsureMigrated(SuiteUserData.TombEditor);

        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(files.SettingsFile)!);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            initialEvents.Add(new LogEventInfo(LogLevel.Warn, nameof(TombEditorSettingsHost), "The settings folder could not be created: " + exception.Message));
        }

        IReadOnlyList<string> legacyRecentFiles = ReadLegacyRecentFiles(static () => Properties.Settings.Default.RecentProjects, initialEvents);
        var host = TombEditorSettingsHost.Start(files, LegacyThemeChoice.Resolve, post: PostToApplication, legacyRecentFiles: legacyRecentFiles);

        foreach (string problem in host.Import.Problems)
            initialEvents.Add(new LogEventInfo(LogLevel.Warn, nameof(TombEditorSettingsHost), "The import of the old configuration: " + problem));

        if (host.Import is { FileFound: true, AlreadyDone: false })
            initialEvents.Add(new LogEventInfo(LogLevel.Info, nameof(TombEditorSettingsHost), $"The old configuration \"{files.LegacyConfigurationFile}\" was imported: {host.Import.Imported} settings."));

        return host;
    }

    // A damaged user.config must not stop the program: the recent files are a convenience. The file is only read, so it stays as it is.
    internal static IReadOnlyList<string> ReadLegacyRecentFiles(Func<IEnumerable<string>?> read, ICollection<LogEventInfo> initialEvents)
    {
        try
        {
            return [.. (read() ?? []).Where(static file => !string.IsNullOrEmpty(file))];
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            initialEvents.Add(new LogEventInfo(LogLevel.Warn, nameof(TombEditorSettingsHost), null, "The list of recent files of the earlier versions cannot be read.", null, exception));

            return [];
        }
    }

    // The settings are written behind the changes; what still waits is written before the program ends. A failure is logged, and the program ends with the values it had.
    private static void FlushSettings(TombEditorSettingsHost settingsHost)
    {
        SettingsWriteResult result = Task.Run(settingsHost.FlushAsync).GetAwaiter().GetResult();

        if (!result.Succeeded)
            LogManager.GetCurrentClassLogger().Warn("The settings are not saved: " + result.Reason);
    }

    private static string? GetStartFile(IReadOnlyList<string> args)
    {
        if (args.Count == 0)
            return null;

        return args[0].EndsWith(".prj", StringComparison.InvariantCultureIgnoreCase)
            || args[0].EndsWith(".prj2", StringComparison.InvariantCultureIgnoreCase) ? args[0] : null;
    }

    private static void ConfigureExceptionHandling(Application application, Logging log, IMessageService messages, BatchReport? batchReport, IServiceProvider services)
    {
        // An exception that nothing handles (the device or the editor cannot be created) ends a batch run with the report, not with a crash window.
        if (batchReport is not null)
            AppDomain.CurrentDomain.UnhandledException += (_, e) => ExitBatch(batchReport, BatchExitCode.UnexpectedError, (e.ExceptionObject as Exception)?.Message ?? "Unhandled exception.");

        application.DispatcherUnhandledException += (_, e) => {
            // No extension runs in batch mode.
            if (batchReport is null && services.GetRequiredService<ExtensionFaults>().TryHandle(e.Exception))
            {
                e.Handled = true;
                return;
            }

            log.HandleException(e.Exception);
            e.Handled = true;

            // Batch mode has no one to ask: the run ends with the report.
            if (batchReport is not null)
                ExitBatch(batchReport, BatchExitCode.UnexpectedError, e.Exception.Message);

            if (AskToClose(messages, e.Exception))
                Environment.Exit(1);
        };
    }

    // Only a Yes ends the program. A box that closes without a choice answers No, and that must not throw away a level that is not saved.
    internal static bool AskToClose(IMessageService messages, Exception exception)
        => messages.ShowConfirmation(exception + Environment.NewLine + Environment.NewLine + "Do you want to close Tomb Editor? Changes that are not saved will be lost. No keeps it running.",
            "Tomb Editor - unhandled exception", defaultValue: false);

    private static void ExitBatch(BatchReport batchReport, BatchExitCode code, string message)
    {
        batchReport.Error(code, message);
        batchReport.End(0, 0, 0, code);
        Environment.Exit((int)code);
    }

    private static void LoadCatalogs(Logging log, IMessageService messages, BatchReport? batchReport)
    {
        if (!Directory.Exists(DefaultPaths.EngineCatalogsDirectory))
        {
            string message = "Directory " + DefaultPaths.EngineCatalogsDirectory + " is missing. Make sure that Tomb Editor is installed correctly.";

            if (batchReport is not null)
                ExitBatch(batchReport, BatchExitCode.StartupFailed, message);

            messages.ShowError(message);
            Environment.Exit(1);
        }

        try
        {
            TrCatalog.LoadCatalog(DefaultPaths.EngineCatalogsDirectory);
            NgCatalog.LoadCatalog(Path.Combine(DefaultPaths.CatalogsDirectory, "NgCatalog.xml"));
        }
        catch (Exception exception)
        {
            log.HandleException(exception);

            if (batchReport is not null)
                ExitBatch(batchReport, BatchExitCode.StartupFailed, "An error occurred while loading a catalog file: " + exception.Message);

            messages.ShowError("An error occurred while loading a catalog file. Files may be missing or corrupted. Check the log file for details.");
            Environment.Exit(1);
        }
    }

    private static void RunEditor(Application application, IServiceProvider services, EditorStart start, ISettings settings, string[] args, string? startFile, Logging log, IMessageService messages, IReadOnlyCollection<LostHotkey> lostKeys)
    {
        try
        {
            var extensions = ActivatorUtilities.CreateInstance<ExtensionStartup>(services);
            extensions.Start(args);
            start.AddNodeCatalogs(extensionsRun: true);

            var mainWindow = ActivatorUtilities.CreateInstance<MainWindow>(services);
            using OpenLevelMark openLevel = services.GetRequiredService<OpenLevelMark>();

            // The other windows see which level file this one has open.
            start.ShowOpenFile(openLevel.Set);

            // An update that another tool runs asks Tomb Editor to save and close. The slot stays taken until the process ends.
            _ = SuiteCloseSlot.AcquireForWindow(SuiteApp.TombEditor, mainWindow, mainWindow.ConfirmCloseForUpdate, mainWindow.CloseForUpdate);

            mainWindow.ContentRendered += (_, _) =>
            {
                // The themes folder is watched from here on, so a theme file that the user drops in or edits shows without a restart.
                services.GetRequiredService<AppThemeService>().StartWatching();

                HotkeyMigrationStartup.ShowLostKeys(lostKeys, messages);
                extensions.ShowFailures();
                OpenStartupLevel(services.GetRequiredService<LevelFileDialogs>(), settings, mainWindow.GetWin32Window(), startFile);
            };
            extensions.Follow(mainWindow);

            application.Run(mainWindow);
        }
        catch (Exception exception)
        {
            log.HandleException(exception);
            messages.ShowError(exception.ToString(), "Tomb Editor - startup failure");
        }

        application.Shutdown();
    }

    private static void OpenStartupLevel(LevelFileDialogs levelFiles, ISettings settings, IWindowOwner owner, string? startFile)
    {
        if (startFile is not null)
        {
            if (startFile.EndsWith(".prj", StringComparison.InvariantCultureIgnoreCase))
                levelFiles.Import(owner, startFile);
            else
                levelFiles.Open(owner, startFile);

            return;
        }

        var recentProjects = settings.Get(UiStateSettings.RecentLevelFiles);

        // A second window starts with a new level instead of asking about the level that the first one has open.
        if (settings.Get(GeneralSettings.OpenLastProjectOnStartup) && recentProjects is { Count: > 0 } && File.Exists(recentProjects[0])
            && !OpenLevelMark.IsOpenInAnotherWindow(recentProjects[0], ownPath: null))
        {
            levelFiles.Open(owner, recentProjects[0]);
        }
    }
}
