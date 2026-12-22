#nullable enable

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Nickelony.Toolkit.AsyncCoordination.Threading;
using Nickelony.Toolkit.Commands;
using System;
using System.Windows.Interop;
using TombEditor.Agent;
using TombEditor.Notifications;
using TombLib.Workbench.AgentBridge;
using TombLib.Workbench.AgentBridge.Instances;
using TombLib.Workbench.Commands;
using TombLib.Workbench.Dialogs;
using TombLib.Workbench.Wpf.AgentBridge;
using TombLib.WPF;
using TombLib.WPF.Services;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Composition;

/// <summary>
/// The agent bridge slice of the composition root: the switch of Tomb Editor in the agent settings of the suite, the guard of the runs of an agent, the bridge host, its controller, the
/// models of the menu switch and of the status indicator, the session that tells when an agent connects, the backup of each level that an agent works on, and the journal of the steps that agents
/// make in a session.
/// </summary>
public static class TombEditorAgentServiceCollectionExtensions
{
    /// <summary>
    /// Registers the agent bridge. Nothing starts until <see cref="TombEditorAgentStartup.Start"/> runs: the bridge serves while the switch of Tomb Editor (off by default) says so, and an agent
    /// reaches the commands of the explicit lists of <see cref="TombEditorAgentRules"/>, asking the user first as the mode of Tomb Editor says.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <param name="bridgeName">The name of the bridge of this window, which its pipe derives from (<see cref="AgentInstance.CreateBridgeName"/>).</param>
    /// <param name="agentSettingsFile">The full path of the agent settings file of the suite.</param>
    /// <returns>The service collection.</returns>
    /// <remarks>
    /// The run activity of the user (<see cref="UserRunActivity"/>) is registered here and read by the undo contributor of the editor, which adds it as a source of groups of the command host,
    /// so the guard knows when the user runs a command. A dialog that a gesture opened is not a run: the guard reads whether the UI thread is in a modal loop for that.
    /// </remarks>
    public static IServiceCollection AddTombEditorAgent(this IServiceCollection services, string bridgeName, string agentSettingsFile)
    {
        services.AddSingleton<UserRunActivity>();
        services.AddSingleton(provider => CreateAgentSettings(provider, agentSettingsFile));
        services.AddSingleton(static provider => new AgentToolSwitch(
            provider.GetRequiredService<SuiteAgentSettingsStore>(),
            AgentTools.TombEditor,
            () => TombEditorAgentDefinition.CreatePermissions(provider.GetRequiredService<CommandHost>())));
        services.AddSingleton(static provider =>
        {
            var text = provider.GetRequiredService<ILocalizationService>();

            return new AgentRunGuard(
                provider.GetRequiredService<AgentToolSwitch>(),
                provider.GetRequiredService<UserRunActivity>(),
                () => text["~TombEditor.Agent.Closed"],
                () => text["~TombEditor.Agent.Busy"],
                static () => ComponentDispatcher.IsThreadModal);
        });

        services.AddSingleton(static provider => new TombEditorAgentCallEffects(provider.GetRequiredService<EditorAccessor>(), provider.GetRequiredService<ILocalizationService>()));

        // The host is registered here and not by AddAgentBridge, which only adds one when there is none: the question that asks the user is wrapped by the checks of the guard, which the
        // library does not know. The rule allows nothing until the controller reads the settings.
        services.AddSingleton(provider => CreateBridge(provider, bridgeName, agentSettingsFile));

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

        services.AddSingleton(static provider => new TombEditorAgentSession(provider.GetRequiredService<AgentBridgeHost>(), provider.GetRequiredService<IUiDispatcher>()));

        // The journal of the steps of an agent session, which edit.session-summary reads. The undo contributor attaches the history of the editor the first time it sees it, and the start of the
        // bridge makes the journal follow the session (the session depends on the command host, so it cannot be a dependency of a contributor).
        services.AddSingleton(static _ => new AgentSessionJournal<UndoStepChanges>());
        services.AddSingleton(static provider => new TombEditorAgentSteps(
            provider.GetRequiredService<AgentSessionJournal<UndoStepChanges>>(),
            provider.GetRequiredService<EditorAccessor>()));
        // The backup of each level that an agent works on.
        services.AddSingleton(static provider => new LevelAgentBackup(provider.GetRequiredService<EditorAccessor>(), LevelAgentBackup.CreateBackups()));
        services.AddSingleton(static provider => new TombEditorAgentSessionBackup(
            provider.GetRequiredService<TombEditorAgentSession>(),
            provider.GetRequiredService<EditorAccessor>(),
            provider.GetRequiredService<LevelAgentBackup>(),
            provider.GetRequiredService<INotificationService>(),
            provider.GetRequiredService<ILocalizationService>()));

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

        return services;
    }

    private static AgentBridgeHost CreateBridge(IServiceProvider provider, string bridgeName, string agentSettingsFile)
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
                Listing = new AgentInstanceListing(AgentInstanceRegistry.BesideSettingsFile(agentSettingsFile), AgentTools.TombEditorId),
                Instructions = TombEditorAgentDefinition.Instructions,
                BeginRun = descriptor => BeginRun(provider, guard, descriptor),
                BeginBatch = _ => BeginBatch(provider, guard),

                // A query opens no undo group, so the gate never sees it: the file is read at every call of it, and of a command that only Full control reaches, which an agent
                // must not see in another mode. The Toolkit has no per-call refusal hook, so a closed command shows up as NotFound, and the instructions say what that means.
                IsOpenFor = agentSwitch.IsOpenBeforeGate,
                RunsWithoutAsking = agentSwitch.RunsWithoutAsking,
                IsFullControl = agentSwitch.IsFullControl,
                DescribeCall = provider.GetRequiredService<TombEditorAgentCallEffects>().Describe
            },
            provider.GetService<ILogger<AgentBridgeHost>>());
    }

    // The gate of an action of an agent: the checks of the guard, then the backup of the level, which the first action on a level writes.
    private static IDisposable? BeginRun(IServiceProvider provider, AgentRunGuard guard, CommandDescriptor descriptor)
    {
        IDisposable? run = guard.Begin(descriptor);

        try
        {
            provider.GetRequiredService<TombEditorAgentSessionBackup>().EnsureBackedUp();
        }
        catch
        {
            run?.Dispose();
            throw;
        }

        return run;
    }

    // The gate of a batch of an agent, which labels its one step as a step of the agent: the checks of the guard, then the backup of the level, as for a run.
    private static IDisposable BeginBatch(IServiceProvider provider, AgentRunGuard guard)
    {
        IDisposable batch = guard.BeginBatch();

        try
        {
            provider.GetRequiredService<TombEditorAgentSessionBackup>().EnsureBackedUp();
        }
        catch
        {
            batch.Dispose();
            throw;
        }

        return batch;
    }

    // Tomb Editor has no switch of an earlier version to move in: the file of the suite is the only place of its agent settings.
    private static SuiteAgentSettingsStore CreateAgentSettings(IServiceProvider provider, string agentSettingsFile)
    {
        var store = new SuiteAgentSettingsStore(agentSettingsFile, provider.GetService<ILogger<SuiteAgentSettingsStore>>());

        store.Load();

        return store;
    }
}
