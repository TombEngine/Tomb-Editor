#nullable enable

using DarkUI.WPF;
using Microsoft.Extensions.DependencyInjection;
using NLog;
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Threading;
using TombLib.Services;
using TombLib.Services.Abstract;
using TombLib.Theming.Wpf;
using TombLib.Updates;
using TombLib.Utils;
using TombLib.Wad.Catalog;
using TombLib.Workbench.AgentBridge;
using TombLib.Workbench.DependencyInjection;
using TombLib.WPF;
using TombLib.WPF.Services;
using TombLib.WPF.Services.Abstract;
using Velopack;
using WadTool.Composition;
using WadTool.Features.Dialogs;
using WadTool.Notifications;
using WadTool.Settings;

namespace WadTool;

internal static class Program
{
    // A debug build checks the container when it is built (every service that is made by its constructor finds what the constructor takes) and when a service is resolved (no
    // scoped service comes from the root of the container, where it would outlive its scope).
#if DEBUG
    private const bool ValidateServices = true;
#else
    private const bool ValidateServices = false;
#endif

    /// <summary>Starts the WPF application with the requested WAD and reference level.</summary>
    [STAThread]
    public static void Main(string[] args)
    {
        // Velopack runs its hooks in the main executable only; here it only notes the start.
        SuiteStartup.Configure(VelopackApp.Build(), SuiteApp.WadTool, args).Run();
        UserSettingsMigration.CopyLatestWhenMissing();

        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

        // An agent starts WadTool.exe --mcp-relay to reach the running program. The relay creates no window and must come before anything that looks at the other instances.
        if (AgentBridgeRelay.TryRun(args, AgentTools.WadTool, SuiteUserData.AgentSettingsFile))
            return;

        var initialEvents = new List<LogEventInfo>();

        // The first start migrates the XML configuration and the recent files of the earlier versions into the JSON file; the live configuration is filled from the store.
        var settings = WadToolSettingsStore.Open(WadToolUserData.SettingsFile, () => WadToolSettingsMigration.ReadInstalled(initialEvents), initialEvents);
        var session = new WadToolSettingsSession(settings);
        var configuration = session.Configuration;

        // Like Tomb Editor, this tool keeps the wheel of the WinForms editor: a combo box or a number box takes the wheel while the pointer is over it, focused or not.
        WheelBehavior.RequireFocus = false;

        // The choice lives in the configuration: a switch of the picker sets the id and writes the file.
        var themeStore = ConfigurationThemeStore.Create(session);

        var services = WPFInitializer.InitializeWPF(new AppThemeOptions(themeStore, SuiteUserData.ThemesFolder) { Suite = new SuiteThemeOptions(SuiteUserData.SuiteThemeFile, SuiteThemeOptions.WadTool) }, WadToolDialogCatalog.Register);
        services.AddSingleton<ICustomGeometrySettingsPresetIOService, CustomGeometrySettingsPresetIOService>();
        services.AddSingleton<IColorPickerService, ColorPickerService>();
        services.AddWadTool(session, WadToolUserData.KeyBindingsFile);
        ServiceProvider provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = ValidateServices, ValidateOnBuild = ValidateServices });
        ServiceLocator.Configure(provider);

        using var log = new Logging(configuration.Log_MinLevel, configuration.Log_WriteToFile, configuration.Log_ArchiveN, initialEvents);
        settings.EndStartupLog();
        if (!DefaultPaths.CheckCatalog(DefaultPaths.EngineCatalogsDirectory, message => provider.GetRequiredService<IMessageService>().ShowError(message, "WadTool")))
        {
            _ = provider.DisposeAtExit();
            return;
        }

        TrCatalog.LoadCatalog(DefaultPaths.EngineCatalogsDirectory);
        var application = Application.Current ?? throw new InvalidOperationException("WPF initialization did not create an application.");
        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(application.Dispatcher));
        Run(application, provider, args, log);
        application.Shutdown();

        // The container ends before the process does, and before the log, because the exit below skips the end of this scope: the agent bridge waits for its stop and withdraws
        // this window from the list of the running instances. The message loop is over, so the disposal waits without the context of the UI thread. The settings are written
        // at the close of the window already.
        _ = provider.DisposeAtExit();
        log.Dispose();

        // The shared rendering device owns a foreground thread after the application shuts down.
        Environment.Exit(0);
    }

    private static void Run(Application application, IServiceProvider provider, string[] args, Logging log)
    {
        var messages = provider.GetRequiredService<IMessageService>();
        var themes = provider.GetRequiredService<AppThemeService>();

        void ReportException(object sender, DispatcherUnhandledExceptionEventArgs e)
        {
            log.HandleException(e.Exception);
            messages.ShowError(e.Exception.ToString(), "WadTool - unhandled exception");
            e.Handled = true;
        }

        application.DispatcherUnhandledException += ReportException;
        try
        {
            var tool = provider.GetRequiredService<WadToolClass>();
            var settings = provider.GetRequiredService<WadToolSettingsSession>();
            var notifications = provider.GetRequiredService<INotificationService>();
            var startup = ParseArguments(args);
            var mainWindow = provider.GetRequiredService<MainWindow>();

            // An update that another tool runs asks WadTool to save and close. The slot stays taken until the process ends.
            _ = SuiteCloseSlot.AcquireForWindow(SuiteApp.WadTool, mainWindow, mainWindow.ConfirmCloseForUpdate, mainWindow.CloseForUpdate);

            mainWindow.ContentRendered += (_, _) => {
                // The themes folder is read and watched once the window is up.
                themes.StartWatching();

                // The agent bridge starts when the user turned it on in Options, and the keys load without blocking the window; a failure of either is logged and the menus and buttons work.
                _ = WadToolStartup.StartAsync(provider, mainWindow);

                // The loads can show a box, and the agent bridge is open already: they are the user's work, so the runs of an agent wait.
                using (provider.GetRequiredService<UserRunActivity>().BeginUserRun())
                {
                    if (startup.ReferenceLevel is not null)
                        WadActions.LoadReferenceLevel(tool, settings.Configuration, mainWindow.GetWin32Window(), startup.ReferenceLevel);
                    if (startup.Wad is not null)
                        WadActions.LoadWad(tool, settings, notifications, mainWindow.GetWin32Window(), true, startup.Wad);
                }
            };
            application.Run(mainWindow);
        }
        catch (Exception exception)
        {
            log.HandleException(exception);
            messages.ShowError(exception.ToString(), "WadTool - startup failure");
        }
        finally
        {
            application.DispatcherUnhandledException -= ReportException;
        }
    }

    private static (string? Wad, string? ReferenceLevel) ParseArguments(IEnumerable<string> arguments)
    {
        string? wad = null;
        string? referenceLevel = null;
        bool loadReferenceLevel = false;
        foreach (var argument in arguments)
        {
            if (argument.Equals("-r", StringComparison.OrdinalIgnoreCase))
            {
                loadReferenceLevel = true;
                continue;
            }

            if (!File.Exists(argument))
                continue;

            if (loadReferenceLevel)
            {
                if (argument.EndsWith("prj2", StringComparison.OrdinalIgnoreCase))
                    referenceLevel = argument;
            }
            else
            {
                wad = argument;
            }

            loadReferenceLevel = false;
        }

        return (wad, referenceLevel);
    }
}
