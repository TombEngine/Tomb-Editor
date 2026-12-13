#nullable enable

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Nickelony.Toolkit.AsyncCoordination.Threading;
using Nickelony.Toolkit.Undo;
using Nickelony.Toolkit.Undo.Commands;
using NLog;
using NLog.Extensions.Logging;
using System;
using TombLib.Workbench.Commands;
using TombLib.Workbench.DependencyInjection;
using TombLib.Workbench.Keys;
using TombLib.Workbench.Wpf.Commands;
using TombLib.Workbench.Wpf.DependencyInjection;
using TombLib.WPF;
using TombLib.WPF.Services.Abstract;
using WadTool.Commands;
using WadTool.Features.Main;
using WadTool.History;
using WadTool.Services;
using WadTool.Settings;

namespace WadTool.Composition;

/// <summary>
/// The composition root of WadTool: everything that the program needs besides what <c>WPFInitializer</c> registers (WPF, the theme and the dialog services).
/// </summary>
public static class WadToolServiceCollectionExtensions
{
    private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

    /// <summary>Registers the tool object, the dialogs, the command host of the workbench and the main window.</summary>
    /// <param name="services">The service collection, as <c>WPFInitializer.InitializeWPF</c> made it.</param>
    /// <param name="settings">The settings session of the program: the store of the settings and the live configuration.</param>
    /// <param name="keyBindingsFile">The full path of the file that holds the shortcuts that the user changed.</param>
    /// <returns>The service collection.</returns>
    /// <remarks>
    /// The dialogs are registered only when the caller did not register its own, so a test supplies fakes first. The tool object is one instance for the program: the narrow
    /// interfaces <see cref="IWadDocument"/> and <see cref="IWadSelection"/> that the commands read are views of it. The tool object needs a synchronization context on the thread
    /// that raises its events, so the program resolves it after it has set one.
    /// </remarks>
    public static IServiceCollection AddWadTool(this IServiceCollection services, WadToolSettingsSession settings, string keyBindingsFile)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(keyBindingsFile);

        services.AddLogging(static builder => builder.AddNLog());

        services.AddSingleton(settings);
        services.AddSingleton(static provider => new WadToolClass(provider.GetRequiredService<WadToolSettingsSession>()));
        services.AddSingleton<IWadDocument>(static provider => provider.GetRequiredService<WadToolClass>());
        services.AddSingleton<IWadSelection>(static provider => provider.GetRequiredService<WadToolClass>());
        services.AddSingleton<WadToolWindowSlot>();
        services.TryAddSingleton<IWadToolDialogs, WadToolDialogs>();
        services.TryAddSingleton<IPreviewPanelFactory, PreviewPanelFactory>();
        services.AddSingleton<WadToolShell>();
        AddUndo(services);

        // The probe is registered first: AddWorkbenchWpf only adds the stock probe when there is none.
        services.AddSingleton<IEditorFocusProbe, WadTreeFocus>();
        services.AddWorkbenchWpf();
        services.AddWorkbenchCommands(CreateHostOptions);
        services.AddWorkbenchKeyBindings(keyBindingsFile);

        // One contributor serves the commands and the keys: two registrations would subscribe to the tool object twice.
        services.AddSingleton<WadToolCommandContributor>();
        services.AddSingleton<ICommandContributor>(static provider => provider.GetRequiredService<WadToolCommandContributor>());
        services.AddSingleton<IKeyBindingContributor>(static provider => provider.GetRequiredService<WadToolCommandContributor>());
        services.AddSingleton<ShortcutTexts>();
        services.AddSingleton<HostCommands>();
        services.AddSingleton<WadToolCommandBindings>();
        services.AddSingleton(static provider => new HostCommandTitles(provider.GetRequiredService<CommandHost>(), AppLocalization.Instance));
        services.AddSingleton(static provider => new CommandFailureReporter(
            provider.GetRequiredService<CommandHost>(),
            provider.GetRequiredService<IMessageService>(),
            "WadTool"));
        services.AddSingleton<ConversionResultReporter>();
        services.AddSingleton(static provider => new UndoRefusalReporter(
            provider.GetRequiredService<CommandHost>(),
            provider.GetRequiredService<IMessageService>(),
            "WadTool"));

        // The reporters listen from their construction, so the window is built after them: a failed run that a user starts, the result of a conversion and the refusal of an
        // undo are shown from the first moment.
        services.AddSingleton(static provider =>
        {
            _ = provider.GetRequiredService<CommandFailureReporter>();
            _ = provider.GetRequiredService<ConversionResultReporter>();
            _ = provider.GetRequiredService<UndoRefusalReporter>();

            return ActivatorUtilities.CreateInstance<MainWindow>(provider);
        });

        return services;
    }

    // One history holds the destination wad, and it is the active history of the tracker, which the undo commands follow. The history has no dispatcher: every change of the wad is made
    // on the UI thread, where the commands and the bindings of the views run. The options are registered with TryAdd, so a test sets a small budget.
    private static void AddUndo(IServiceCollection services)
    {
        services.TryAddSingleton(new WadHistoryOptions());
        services.AddSingleton(static _ => new UndoTracker(reportFault: static exception => s_logger.Error(exception, "An undo step failed.")));
        services.AddSingleton(static provider => new WadHistory(
            provider.GetRequiredService<WadToolClass>(),
            provider.GetRequiredService<UndoTracker>(),
            provider.GetRequiredService<WadHistoryOptions>(),
            provider.GetRequiredService<ILocalizationService>()));

        services.AddSingleton(static provider => new UndoCommandSet(
            provider.GetRequiredService<UndoTracker>(),
            CreateUndoOptions(provider)));

        services.AddSingleton<WadToolUndoContributor>();
        services.AddSingleton<ICommandContributor>(static provider => provider.GetRequiredService<WadToolUndoContributor>());
        services.AddSingleton<IKeyBindingContributor>(static provider => provider.GetRequiredService<WadToolUndoContributor>());
    }

    private static UndoCommandOptions CreateUndoOptions(IServiceProvider provider)
    {
        var history = provider.GetRequiredService<WadHistory>();

        return new UndoCommandOptions { Dispatcher = provider.GetService<IUiDispatcher>(), UndoAsync = history.UndoAsync, RedoAsync = history.RedoAsync };
    }

    private static CommandHostOptions CreateHostOptions(IServiceProvider provider)
        => new()
        {
            Dispatcher = provider.GetService<IUiDispatcher>(),
            ReportFault = static exception => s_logger.Error(exception, "A command or a surface of WadTool failed.")
        };
}
