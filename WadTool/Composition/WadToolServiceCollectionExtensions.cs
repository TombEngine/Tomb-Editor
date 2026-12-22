#nullable enable

using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Nickelony.Toolkit.AsyncCoordination.Threading;
using Nickelony.Toolkit.Undo;
using Nickelony.Toolkit.Undo.Commands;
using NLog;
using NLog.Extensions.Logging;
using System;
using System.Linq;
using TombLib.Utils;
using TombLib.Workbench.AgentBridge;
using TombLib.Workbench.AgentBridge.Instances;
using TombLib.Workbench.Commands;
using TombLib.Workbench.DependencyInjection;
using TombLib.Workbench.Dialogs;
using TombLib.Workbench.Keys;
using TombLib.Workbench.Wpf.AgentBridge;
using TombLib.Workbench.Wpf.Commands;
using TombLib.Workbench.Wpf.DependencyInjection;
using TombLib.WPF;
using TombLib.WPF.Services;
using TombLib.WPF.Services.Abstract;
using WadTool.Agent;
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
    /// <param name="agentBridgeName">
    /// The name of the agent bridge, which its pipe derives from, or <see langword="null"/> for a new name of this window (<see cref="AgentInstance.CreateBridgeName"/>); a test gives a
    /// name it knows.
    /// </param>
    /// <param name="agentSettingsFile">
    /// The agent settings file of the suite, or <see langword="null"/> for the one of the user (<see cref="SuiteUserData.AgentSettingsFile"/>); a test gives a file of its own.
    /// </param>
    /// <returns>The service collection.</returns>
    /// <remarks>
    /// The dialogs, the prompts and the launcher of the editors are registered only when the caller did not register its own, so a test supplies fakes first. The tool windows of
    /// an editor belong to its editor session.
    /// </remarks>
    public static IServiceCollection AddWadTool(
        this IServiceCollection services,
        WadToolSettingsSession settings,
        string keyBindingsFile,
        string? agentBridgeName = null,
        string? agentSettingsFile = null)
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
        AddAgent(services, agentBridgeName ?? AgentInstance.CreateBridgeName(AgentTools.WadToolId), agentSettingsFile ?? SuiteUserData.AgentSettingsFile);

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
    /// <param name="services">The service collection, which holds the settings session, the dialogs and prompts, the launcher of the editors, the run activity of the user and the language service.</param>
    /// <returns>The service collection.</returns>
    /// <remarks>
    /// <see cref="AddWadTool"/> registers them with the rest of the program, and the command reference for agents (<see cref="WadToolAgentReference"/>) registers them
    /// alone to describe their commands. The configuration is the live one of the settings session. The registered notifications are those of the main window, which shows
    /// what is posted to them; an editor window has notifications of its own. The history belongs to the session of the destination wad and is the active history of the
    /// tracker, which the undo commands follow. The history has no dispatcher: every change of the wad is made on the UI thread, where the commands and the bindings of the
    /// views run. The options of the history and the reference wad of the newer engine are registered with TryAdd, so a test sets a small budget and a reference wad of its own.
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
        services.AddSingleton<WadAnimationService>();
        services.AddSingleton<WadMeshService>();

        // One contributor serves the commands and the keys: two registrations would follow the messenger twice.
        services.AddSingleton<WadToolCommandContributor>();
        services.AddSingleton<ICommandContributor>(static provider => provider.GetRequiredService<WadToolCommandContributor>());
        services.AddSingleton<IKeyBindingContributor>(static provider => provider.GetRequiredService<WadToolCommandContributor>());
        services.AddSingleton<ICommandContributor, WadContentCommandContributor>();
        services.AddSingleton<ICommandContributor, WadAnimationCommandContributor>();
        services.AddSingleton<ICommandContributor, WadMeshCommandContributor>();
        services.AddSingleton<ICommandContributor, WadLibraryCommandContributor>();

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

    // The bridge host is registered and starts nothing; the controller starts it when the switch of WadTool in the agent settings of the suite (off by default) says so. An agent
    // reaches the commands of the explicit list of WadToolAgentRules, asking the user first as the mode of WadTool says, through a runner whose gate, the shared run guard, labels
    // the steps of an agent and refuses a run while the command is closed or the user is busy. The user is busy while a run of theirs is open, its questions and editor windows
    // included, and while WadTool asks a question outside a run (UserRunActivity.BeginUserRun).
    private static void AddAgent(IServiceCollection services, string bridgeName, string agentSettingsFile)
    {
        services.AddSingleton<UserRunActivity>();
        services.AddSingleton(provider => CreateAgentSettings(provider, agentSettingsFile));
        services.AddSingleton(static provider => new AgentToolSwitch(
            provider.GetRequiredService<SuiteAgentSettingsStore>(),
            AgentTools.WadTool,
            () => WadToolAgentDefinition.CreatePermissions(provider.GetRequiredService<CommandHost>())));
        services.AddSingleton(static provider =>
        {
            var text = provider.GetRequiredService<ILocalizationService>();

            return new AgentRunGuard(
                provider.GetRequiredService<AgentToolSwitch>(),
                provider.GetRequiredService<UserRunActivity>(),
                () => text["~WadToolCommands.AgentClosed"],
                () => text["~WadToolCommands.AgentBusy"]);
        });

        // The host is registered here and not by AddAgentBridge, which only adds one when there is none: the question that asks the user is wrapped by the checks of the guard,
        // which the library does not know. The rule allows nothing until the controller reads the settings.
        services.AddSingleton(provider =>
        {
            var agentSwitch = provider.GetRequiredService<AgentToolSwitch>();
            var guard = provider.GetRequiredService<AgentRunGuard>();

            return new AgentBridgeHost(
                provider.GetRequiredService<CommandHost>(),
                AgentAllowRule.None,
                provider.GetService<IAgentApprovalPrompt>() is { } inner ? guard.Wrap(inner) : null,
                new AgentBridgeOptions
                {
                    Name = bridgeName,
                    Listing = new AgentInstanceListing(AgentInstanceRegistry.BesideSettingsFile(agentSettingsFile), AgentTools.WadToolId),
                    Instructions = WadToolAgentDefinition.Instructions,
                    BeginRun = guard.Begin,
                    BeginBatch = _ => guard.BeginBatch(),

                    // A query opens no undo group, so the gate never sees it: the file is read at every call of it, and of a command that only Full control reaches, which an
                    // agent must not see in another mode. The Toolkit has no per-call refusal hook, so a closed command shows up as NotFound, and the instructions say what that means.
                    IsOpenFor = agentSwitch.IsOpenBeforeGate,
                    RunsWithoutAsking = agentSwitch.RunsWithoutAsking
                },
                provider.GetService<ILogger<AgentBridgeHost>>());
        });

        services.AddSingleton<AgentBridgeUserRequest>();
        services.AddSingleton(static provider => new AgentToolController(
            provider.GetRequiredService<AgentBridgeHost>(),
            provider.GetRequiredService<SuiteAgentSettingsStore>(),
            provider.GetRequiredService<AgentToolSwitch>(),
            provider.GetRequiredService<IAgentApprovalPrompt>(),
            provider.GetRequiredService<ILocalizationService>(),
            provider.GetRequiredService<IUiDispatcher>(),
            provider.GetRequiredService<AgentBridgeUserRequest>(),
            provider.GetRequiredService<IMessageBoxService>(),
            provider.GetService<ILogger<AgentToolController>>()));

        // The dialogs open the agent settings, but the bridge needs the command host, whose contributors need the dialogs: they get the bridge when Options opens,
        // since a factory cycle is not detected by the container and hangs the start.
        services.AddSingleton<Func<AgentToolController>>(static provider => () => provider.GetRequiredService<AgentToolController>());

        // The models of the menu switch and of the status indicator keep a localization service of their own: keying it to a model changes the instance.
        services.AddSingleton(static provider => new AgentSwitchViewModel(
            provider.GetRequiredService<AgentToolController>(),
            provider.GetRequiredService<AgentBridgeUserRequest>(),
            provider.GetRequiredService<IMessageBoxService>(),
            new LocalizationService(),
            provider.GetRequiredService<IUiDispatcher>()));
        services.AddSingleton(static provider => new AgentStatusViewModel(
            provider.GetRequiredService<AgentToolController>(),
            new LocalizationService(),
            provider.GetRequiredService<IUiDispatcher>()));
    }

    // The file is read when the store is first needed.
    private static SuiteAgentSettingsStore CreateAgentSettings(IServiceProvider provider, string agentSettingsFile)
    {
        var store = new SuiteAgentSettingsStore(agentSettingsFile, provider.GetService<ILogger<SuiteAgentSettingsStore>>());

        store.Load();

        return store;
    }

    private static CommandHostOptions CreateHostOptions(IServiceProvider provider)
        => new()
        {
            Dispatcher = provider.GetService<IUiDispatcher>(),
            CannotBeUndone = static id => WadToolAgentDefinition.CannotBeUndone.Contains(id),
            ReportFault = static exception => s_logger.Error(exception, "A command or a surface of WadTool failed.")
        };
}
