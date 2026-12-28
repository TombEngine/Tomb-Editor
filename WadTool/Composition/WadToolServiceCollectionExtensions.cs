#nullable enable

using CommunityToolkit.Mvvm.Messaging;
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
using WadTool.Documents;
using WadTool.Editors;
using WadTool.Features.Main;
using WadTool.History;
using WadTool.Notifications;
using WadTool.Operations;
using WadTool.Services;
using WadTool.Sessions;
using WadTool.Settings;

namespace WadTool.Composition;

/// <summary>
/// The composition root of WadTool: everything that the program needs besides what <c>WPFInitializer</c> registers (WPF, the theme and the dialog services).
/// </summary>
public static class WadToolServiceCollectionExtensions
{
    private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

    /// <summary>Registers the services of the open wads, the dialogs, the command host of the workbench and the main window.</summary>
    /// <param name="services">The service collection, as <c>WPFInitializer.InitializeWPF</c> made it.</param>
    /// <param name="settings">The settings session of the program: the store of the settings and the live configuration.</param>
    /// <param name="keyBindingsFile">The full path of the file that holds the shortcuts that the user changed.</param>
    /// <returns>The service collection.</returns>
    /// <remarks>
    /// The dialogs, the prompts and the launcher of the editors are registered only when the caller did not register its own, so a test supplies fakes first. The tool windows of
    /// an editor belong to its editor session.
    /// </remarks>
    public static IServiceCollection AddWadTool(this IServiceCollection services, WadToolSettingsSession settings, string keyBindingsFile)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(keyBindingsFile);

        services.AddLogging(static builder => builder.AddNLog());

        services.AddSingleton(settings);
        services.AddSingleton<WadToolWindowSlot>();
        services.TryAddSingleton<IWadToolDialogs, WadToolDialogs>();
        services.TryAddSingleton<IWadFilePrompts, WadFilePrompts>();
        services.TryAddSingleton<IWadObjectPrompts, WadObjectPrompts>();
        services.TryAddSingleton<IEditorLauncher, EditorLauncher>();
        services.TryAddScoped<EditorToolWindows>();
        services.TryAddSingleton<IPreviewPanelFactory, PreviewPanelFactory>();
        AddUndo(services);

        // The probe is registered first: AddWorkbenchWpf only adds the stock probe when there is none.
        services.AddSingleton<IEditorFocusProbe, WadTreeFocus>();
        services.AddWorkbenchWpf();
        services.AddWorkbenchCommands(CreateHostOptions);
        services.AddWorkbenchKeyBindings(keyBindingsFile);
        services.AddWadToolCommandContributors();
        services.AddSingleton<ShortcutTexts>();
        services.AddSingleton<HostCommands>();
        services.AddSingleton<WadToolCommandBindings>();
        services.AddSingleton(static provider => new HostCommandTitles(provider.GetRequiredService<CommandHost>(), AppLocalization.Instance));
        services.AddSingleton(static provider => new CommandFailureReporter(
            provider.GetRequiredService<CommandHost>(),
            provider.GetRequiredService<IMessageService>(),
            "WadTool"));
        services.AddSingleton<ConversionResultReporter>();
        services.AddWadToolExtensions();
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

    /// <summary>
    /// Registers the messenger, the workspace with the session of each open wad and the state of each wad, the editor sessions with the undo stack of each editor, the
    /// configuration, the notifications of the main window, the reference level, the history of a wad, the operations that the commands run and the contributors of the wad
    /// commands.
    /// </summary>
    /// <param name="services">The service collection, which holds the settings session, the dialogs and prompts, the launcher of the editors and the language service.</param>
    /// <returns>The service collection.</returns>
    /// <remarks>
    /// <see cref="AddWadTool"/> registers them with the rest of the program, and a test registers them alone. The configuration is the live one of the settings session. The
    /// registered notifications are those of the main window, which shows what is posted to them; an editor window has notifications of its own. The history belongs to the
    /// session of the destination wad and is the active history of the tracker, which the undo commands follow. The history has no dispatcher: every change of the wad is made
    /// on the UI thread, where the commands and the bindings of the views run. The options of the history and the reference wad of the newer engine are registered with TryAdd,
    /// so a test sets a small budget and a reference wad of its own.
    /// </remarks>
    public static IServiceCollection AddWadToolCommandContributors(this IServiceCollection services)
    {
        services.AddWadToolMessenger();
        services.AddWadSessionServices();
        services.AddEditorSessionServices();
        services.AddSingleton(static provider => provider.GetRequiredService<WadToolSettingsSession>().Configuration);
        services.AddSingleton<NotificationService>();
        services.AddSingleton<INotificationService>(static provider => provider.GetRequiredService<NotificationService>());

        services.AddSingleton<ReferenceLevelService>();
        services.AddSingleton<IReferenceLevelService>(static provider => provider.GetRequiredService<ReferenceLevelService>());

        // Every editor has its own undo stack, which announces its changes on the messenger of the editor.
        services.TryAddScoped(static provider => new WadToolUndoManager(
            provider.GetRequiredKeyedService<IMessenger>(EditorSession.MessengerKey),
            provider.GetRequiredService<Configuration>()));

        services.TryAddSingleton(new WadHistoryOptions());
        services.AddSingleton(static _ => new UndoTracker(reportFault: static exception => s_logger.Error(exception, "An undo step failed.")));
        // Every wad session can resolve its services, but only the destination is edited and only its unsaved mark is the tool's, so only its session has a history: made in the
        // source session, a history would take the tracker from the destination's.
        services.AddScoped(static provider => new WadHistory(
            DestinationSession(provider),
            provider.GetRequiredService<WadDocumentState>(),
            provider.GetRequiredService<IWadWorkspace>(),
            provider.GetRequiredService<IMessenger>(),
            provider.GetRequiredService<UndoTracker>(),
            provider.GetRequiredService<WadHistoryOptions>(),
            provider.GetRequiredService<ILocalizationService>()));

        services.TryAddSingleton(TombEngineReferenceWad.Shipped);
        services.AddSingleton<WadToolShell>();
        services.AddSingleton<WadFileService>();
        services.AddSingleton<WadContentService>();
        services.AddSingleton<WadModelService>();

        // One contributor serves the commands and the keys: two registrations would follow the messenger twice.
        services.AddSingleton<WadToolCommandContributor>();
        services.AddSingleton<ICommandContributor>(static provider => provider.GetRequiredService<WadToolCommandContributor>());
        services.AddSingleton<IKeyBindingContributor>(static provider => provider.GetRequiredService<WadToolCommandContributor>());

        return services;
    }

    // The session of a scope that must be the destination's; the session of another scope, or none, throws.
    private static WadSession DestinationSession(IServiceProvider provider)
    {
        var session = provider.GetRequiredService<WadSession>();

        return session == provider.GetRequiredService<IWadWorkspace>().Destination
            ? session
            : throw new InvalidOperationException("The scope belongs to a wad session that is not the destination: only the destination wad has a history.");
    }

    // The undo commands of the workbench, over the active history of the tracker, which is the history of the destination wad (AddWadToolCommandContributors).
    private static void AddUndo(IServiceCollection services)
    {
        services.AddSingleton(static provider => new UndoCommandSet(
            provider.GetRequiredService<UndoTracker>(),
            new UndoCommandOptions { Dispatcher = provider.GetService<IUiDispatcher>(), UndoAsync = WadHistory.UndoAsync, RedoAsync = WadHistory.RedoAsync }));

        services.AddSingleton<WadToolUndoContributor>();
        services.AddSingleton<ICommandContributor>(static provider => provider.GetRequiredService<WadToolUndoContributor>());
        services.AddSingleton<IKeyBindingContributor>(static provider => provider.GetRequiredService<WadToolUndoContributor>());
    }

    private static CommandHostOptions CreateHostOptions(IServiceProvider provider)
        => new()
        {
            Dispatcher = provider.GetService<IUiDispatcher>(),
            ReportFault = static exception => s_logger.Error(exception, "A command or a surface of WadTool failed.")
        };
}
