#nullable enable

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Nickelony.Toolkit.AsyncCoordination.Threading;
using Nickelony.Toolkit.Undo;
using Nickelony.Toolkit.Undo.Commands;
using NLog;
using NLog.Extensions.Logging;
using SoundTool.Agent;
using SoundTool.Commands;
using SoundTool.Services;
using SoundTool.Settings;
using SoundTool.ViewModels;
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

namespace SoundTool.Composition;

/// <summary>
/// The composition root of SoundTool: everything that the program needs besides what <c>WPFInitializer</c> registers (WPF, the theme and the dialog services).
/// </summary>
public static class SoundToolServiceCollectionExtensions
{
    private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

    /// <summary>
    /// Registers the view models, the dialogs, the settings, the command host with the commands and the key bindings of SoundTool, and the main window.
    /// </summary>
    /// <param name="services">The service collection, as <c>WPFInitializer.InitializeWPF</c> made it.</param>
    /// <param name="settings">The settings of the program.</param>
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
    /// <para>
    /// The dialogs are registered only when the caller did not register its own, so a test supplies fakes first. The probe that tells where the
    /// editor tier of the key bindings applies is registered before <c>AddWorkbenchWpf</c>, which keeps what is there (see <see cref="SoundEditingFocus"/>).
    /// </para>
    /// <para>
    /// The contributor is one instance for the commands and the keys: two registrations would make two subscriptions to the view model.
    /// The undo history and its commands (<see cref="SoundToolUndoContributor"/>) and the agent bridge (<see cref="AgentToolController"/>, off until the switch of SoundTool in
    /// the agent settings of the suite turns it on) are part of this root.
    /// </para>
    /// </remarks>
    public static IServiceCollection AddSoundTool(
        this IServiceCollection services,
        ISoundToolSettingsStore settings,
        string keyBindingsFile,
        string? agentBridgeName = null,
        string? agentSettingsFile = null)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentException.ThrowIfNullOrWhiteSpace(keyBindingsFile);

        services.AddLogging(static builder => builder.AddNLog());

        services.AddSingleton(settings);
        services.TryAddSingleton<ISoundToolDialogs, SoundToolDialogs>();
        services.TryAddSingleton<ISoundClipboard, WpfSoundClipboard>();
        services.TryAddSingleton<ISoundPlayer, WadSoundPlayerAdapter>();
        services.AddSingleton<MainViewModel>();

        services.AddSingleton<IEditorFocusProbe, SoundEditingFocus>();
        services.AddWorkbenchWpf();
        services.AddWorkbenchCommands(CreateHostOptions);
        services.AddWorkbenchKeyBindings(keyBindingsFile);

        AddUndo(services);

        services.AddSingleton<SoundToolCommandContributor>();
        services.AddSingleton<ICommandContributor>(static provider => provider.GetRequiredService<SoundToolCommandContributor>());
        services.AddSingleton<IKeyBindingContributor>(static provider => provider.GetRequiredService<SoundToolCommandContributor>());

        services.AddSingleton<HostCommands>();
        services.AddSingleton(static provider => new HostCommandTitles(provider.GetRequiredService<CommandHost>(), AppLocalization.Instance));
        services.AddSingleton<ShortcutTexts>();
        services.AddSingleton(static provider => new CommandFailureReporter(
            provider.GetRequiredService<CommandHost>(),
            provider.GetRequiredService<IMessageService>(),
            "SoundTool"));

        AddAgent(services, agentBridgeName ?? AgentInstance.CreateBridgeName(AgentTools.SoundToolId), agentSettingsFile ?? SuiteUserData.AgentSettingsFile);

        // The reporter listens from its construction, so the window is built after it: a failed run that a user starts is shown from the first moment.
        services.AddSingleton(static provider =>
        {
            _ = provider.GetRequiredService<CommandFailureReporter>();

            return ActivatorUtilities.CreateInstance<MainWindow>(provider);
        });

        return services;
    }

    // One history holds the catalog, and it is the active history of the tracker, which the undo commands follow. The history has no dispatcher: every change of the catalog
    // is made on the UI thread, which is where the commands and the bindings of the views run.
    private static void AddUndo(IServiceCollection services)
    {
        services.AddSingleton(static _ => new UndoTracker(reportFault: static exception => s_logger.Error(exception, "An undo step failed.")));

        services.AddSingleton(static provider =>
        {
            var tracker = provider.GetRequiredService<UndoTracker>();
            var history = tracker.CreateHistory("catalog");

            tracker.ActiveHistory = history;

            return history;
        });

        services.AddSingleton(static provider => new UndoCommandSet(
            provider.GetRequiredService<UndoTracker>(),
            new UndoCommandOptions { Dispatcher = provider.GetService<IUiDispatcher>() }));

        services.AddSingleton<SoundToolUndoContributor>();
        services.AddSingleton<ICommandContributor>(static provider => provider.GetRequiredService<SoundToolUndoContributor>());
        services.AddSingleton<IKeyBindingContributor>(static provider => provider.GetRequiredService<SoundToolUndoContributor>());
    }

    // The bridge host is registered and starts nothing; the controller starts it when the switch of SoundTool in the agent settings of the suite (off by default) says so. An agent
    // reaches the commands of the kinds Query and Action that SoundToolAgentRules lets through, asking the user first as the mode of SoundTool says; the rule allows nothing
    // until the controller starts. A call is refused once the file on the disk says off, so a switch turned off in another program takes effect at once.
    private static void AddAgent(IServiceCollection services, string bridgeName, string agentSettingsFile)
    {
        services.AddSingleton(provider => CreateAgentSettings(provider, agentSettingsFile));
        services.AddSingleton(static provider => new AgentToolSwitch(
            provider.GetRequiredService<SuiteAgentSettingsStore>(),
            AgentTools.SoundTool,
            () => SoundToolAgentDefinition.CreatePermissions(provider.GetRequiredService<CommandHost>())));

        services.AddAgentBridge(
            static _ => AgentAllowRule.None,
            provider =>
            {
                var agentSwitch = provider.GetRequiredService<AgentToolSwitch>();

                return new AgentBridgeOptions
                {
                    Name = bridgeName,
                    Listing = new AgentInstanceListing(AgentInstanceRegistry.BesideSettingsFile(agentSettingsFile), AgentTools.SoundToolId),
                    Instructions = SoundToolAgentDefinition.Instructions,
                    IsOpenFor = descriptor => agentSwitch.IsOpenFor(descriptor.Id),
                    RunsWithoutAsking = agentSwitch.RunsWithoutAsking
                };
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
            CannotBeUndone = static id => SoundToolAgentDefinition.CannotBeUndone.Contains(id),
            ReportFault = static exception => s_logger.Error(exception, "A command or a surface of SoundTool failed.")
        };
}
