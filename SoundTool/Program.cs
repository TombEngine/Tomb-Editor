#nullable enable

using DarkUI.WPF;
using Microsoft.Extensions.DependencyInjection;
using SoundTool.Services;
using SoundTool.ViewModels;
using SoundTool.Views;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows;
using TombLib.Theming.Wpf;
using TombLib.Updates;
using TombLib.Utils;
using TombLib.Wad.Catalog;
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
        var configuration = new Configuration().LoadOrUseDefault<Configuration>();
        using var mutex = new Mutex(false, "{CB5908BE-8C0C-435E-886D-3B3B67308FB0}");
        var (archive, referenceLevel) = ParseArguments(args);
        bool ownsMutex = false;
        try
        {
            ownsMutex = mutex.WaitOne(TimeSpan.Zero, true);
        }
        catch (AbandonedMutexException)
        {
            ownsMutex = true;
        }

        if (!configuration.SoundTool_AllowMultipleInstances && !ownsMutex)
        {
            if (archive is not null)
                SingleInstanceManagement.Send(Process.GetCurrentProcess(), [Path.GetExtension(archive)], archive);
            else
                SingleInstanceManagement.Bump(Process.GetCurrentProcess());

            return;
        }

        try
        {
            Run(configuration, archive, referenceLevel);
        }
        finally
        {
            if (ownsMutex)
                mutex.ReleaseMutex();
        }
    }

    private static void Run(Configuration configuration, string? archive, string? referenceLevel)
    {
        configuration.MigrateLegacyBrightness();

        // Like Tomb Editor, this tool keeps the wheel of the WinForms editor: a combo box or a number box takes the wheel while the pointer is over it, focused or not.
        WheelBehavior.RequireFocus = false;
        using var logging = new Logging(configuration.Log_MinLevel, configuration.Log_WriteToFile, configuration.Log_ArchiveN, []);

        // The choice lives in the configuration: a switch of the picker sets the id and writes the file.
        var themeOptions = new AppThemeOptions(ConfigurationThemeStore.Create(configuration), SuiteUserData.ThemesFolder)
        {
            Suite = new SuiteThemeOptions(SuiteUserData.SuiteThemeFile, SuiteThemeOptions.SoundTool)
        };
        var services = WPFInitializer.InitializeWPF(themeOptions, catalog => catalog.Add<OptionsViewModel, OptionsWindow>());
        Localizer.Instance.LoadFile("SoundTool");
        services.AddSingleton(configuration);
        services.AddSingleton<ISoundToolDialogs, SoundToolDialogs>();
        services.AddSingleton<MainViewModel>();
        using var provider = services.BuildServiceProvider();
        ServiceLocator.Configure(provider);
        var application = Application.Current;
        application.DispatcherUnhandledException += (_, e) => {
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
            var window = new MainWindow(configuration, viewModel);

            // An update that another tool runs asks SoundTool to save and close. The slot stays taken until the process ends.
            _ = SuiteCloseSlot.AcquireForWindow(SuiteApp.SoundTool, window, window.ConfirmCloseForUpdate, window.CloseForUpdate);

            application.MainWindow = window;
            application.ShutdownMode = ShutdownMode.OnMainWindowClose;
            window.ContentRendered += Initialize;
            application.Run(window);

            void Initialize(object? sender, EventArgs e)
            {
                window.ContentRendered -= Initialize;
                provider.GetRequiredService<AppThemeService>().StartWatching();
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
