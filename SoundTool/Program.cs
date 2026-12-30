#nullable enable

using DarkUI.WPF;
using Microsoft.Extensions.DependencyInjection;
using NLog;
using SoundTool.Composition;
using SoundTool.Services;
using SoundTool.Settings;
using SoundTool.ViewModels;
using SoundTool.Views;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows;
using TombLib.Extensions.Hosting;
using TombLib.Theming.Wpf;
using TombLib.Updates;
using TombLib.Utils;
using TombLib.Wad.Catalog;
using TombLib.Workbench.Wpf.Extensions;
using TombLib.Workbench.Wpf.Extensions.Panels;
using TombLib.Workbench.Wpf.Input;
using TombLib.WPF;
using TombLib.WPF.Services;
using TombLib.WPF.Services.Abstract;
using Velopack;

namespace SoundTool;

internal static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        // Velopack runs its hooks in the main executable only; here it only notes the start.
        SuiteStartup.Configure(VelopackApp.Build(), SuiteApp.SoundTool, args).Run();
        UserSettingsMigration.CopyLatestWhenMissing();

        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

        var startupLog = new List<LogEventInfo>();
        var configuration = SoundToolSettingsStore.Open(SoundToolUserData.SettingsFile, () => SoundToolSettingsMigration.ReadInstalled(startupLog), startupLog);
        using var mutex = new Mutex(false, "{CB5908BE-8C0C-435E-886D-3B3B67308FB0}");
        var (archive, referenceLevel) = ParseArguments(args);
        bool ownsMutex = SingleInstanceManagement.TryOwn(mutex, TimeSpan.Zero);

        // The program that runs already cannot take an extension in, so one of the command line gets a window of its own.
        if (!configuration.Current.AllowMultipleInstances && !ownsMutex && ExtensionArguments.Parse(args).Folders.Count == 0)
        {
            bool answered = SingleInstanceManagement.TryHandOver(mutex, () => HandOver(archive), TimeSpan.FromSeconds(10), out ownsMutex);

            if (!answered)
                MessageBox.Show("SoundTool is already running but does not answer.", "SoundTool", MessageBoxButton.OK, MessageBoxImage.Warning);

            if (!ownsMutex)
                return;
        }

        try
        {
            Run(args, configuration, startupLog, archive, referenceLevel);
        }
        finally
        {
            if (ownsMutex)
                mutex.ReleaseMutex();
        }
    }

    // Gives the catalog to the running copy, or only brings that copy to the front.
    private static bool HandOver(string? archive)
    {
        using var current = Process.GetCurrentProcess();

        return archive is not null && SingleInstanceManagement.Send(current, [Path.GetExtension(archive)], archive) || SingleInstanceManagement.Bump(current);
    }

    private static void Run(string[] args, SoundToolSettingsStore configuration, List<LogEventInfo> startupLog, string? archive, string? referenceLevel)
    {
        // Like Tomb Editor, this tool keeps the wheel of the WinForms editor: a combo box or a number box takes the wheel while the pointer is over it, focused or not.
        WheelBehavior.RequireFocus = false;
        using var logging = new Logging(LogLevel.FromString(configuration.Current.LogMinLevel), configuration.Current.LogWriteToFile, configuration.Current.LogArchiveCount, startupLog);
        configuration.EndStartupLog();

        // The choice lives in the configuration: a switch of the picker sets the id and writes the file.
        var themeOptions = new AppThemeOptions(ConfigurationThemeStore.Create(configuration), SuiteUserData.ThemesFolder)
        {
            Suite = new SuiteThemeOptions(SuiteUserData.SuiteThemeFile, SuiteThemeOptions.SoundTool)
        };
        var services = WPFInitializer.InitializeWPF(themeOptions, static catalog => catalog.AddExtensionDialogs().Add<OptionsViewModel, OptionsWindow>());
        services.AddSoundTool(configuration, SoundToolUserData.KeyBindingsFile);
        using var provider = services.BuildServiceProvider();
        ServiceLocator.Configure(provider);

        var application = Application.Current;
        application.DispatcherUnhandledException += (_, e) => {
            if (provider.GetRequiredService<ExtensionFaults>().TryHandle(e.Exception))
            {
                e.Handled = true;
                return;
            }

            logging.HandleException(e.Exception);
            provider.GetRequiredService<IMessageService>().ShowError(e.Exception.Message, "SoundTool");
            e.Handled = true;
        };

        try
        {
            if (!DefaultPaths.CheckCatalog(DefaultPaths.EngineCatalogsDirectory, message => provider.GetRequiredService<IMessageService>().ShowError(message, "SoundTool")))
                return;

            TrCatalog.LoadCatalog(DefaultPaths.EngineCatalogsDirectory);
            var viewModel = provider.GetRequiredService<MainViewModel>();

            var extensions = ActivatorUtilities.CreateInstance<ExtensionStartup>(provider);
            extensions.Start(args);

            var window = provider.GetRequiredService<MainWindow>();

            // An update that another tool runs asks SoundTool to save and close. The slot stays taken until the process ends.
            _ = SuiteCloseSlot.AcquireForWindow(SuiteApp.SoundTool, window, window.ConfirmCloseForUpdate, window.CloseForUpdate);

            application.MainWindow = window;
            application.ShutdownMode = ShutdownMode.OnMainWindowClose;
            window.ContentRendered += Initialize;
            extensions.Follow(window);
            application.Run(window);

            void Initialize(object? sender, EventArgs e)
            {
                window.ContentRendered -= Initialize;
                provider.GetRequiredService<AppThemeService>().StartWatching();
                _ = WindowKeys.StartAsync(provider, window);
                extensions.ShowFailures();
                viewModel.Initialize(archive, referenceLevel);
            }
        }
        catch (Exception exception)
        {
            logging.HandleException(exception);
            provider.GetRequiredService<IMessageService>().ShowError(exception.ToString(), "SoundTool startup failed");
        }
        finally
        {
            application.Shutdown();
        }
    }

    private static (string? Archive, string? ReferenceLevel) ParseArguments(IEnumerable<string> args)
    {
        string? archive = null;
        string? referenceLevel = null;
        bool referenceNext = false;
        foreach (var argument in args)
        {
            if (argument.Equals("-r", StringComparison.OrdinalIgnoreCase))
            {
                referenceNext = true;
                continue;
            }

            if (!File.Exists(argument))
                continue;

            var extension = Path.GetExtension(argument);
            if (referenceNext && extension.Equals(".prj2", StringComparison.OrdinalIgnoreCase))
                referenceLevel = argument;
            else if (!referenceNext && (extension.Equals(".xml", StringComparison.OrdinalIgnoreCase) || extension.Equals(".txt", StringComparison.OrdinalIgnoreCase)))
                archive = argument;

            referenceNext = false;
        }

        return (archive, referenceLevel);
    }
}
