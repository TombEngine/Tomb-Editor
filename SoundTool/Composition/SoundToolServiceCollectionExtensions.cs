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
using TombLib.Workbench.AgentBridge;
using TombLib.Workbench.Commands;
using TombLib.Workbench.DependencyInjection;
using TombLib.Workbench.Keys;
using TombLib.Workbench.Wpf.Commands;
using TombLib.Workbench.Wpf.DependencyInjection;
using TombLib.WPF;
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
    /// <param name="agentBridgeName">The name of the agent bridge, which its pipe derives from; a test gives a name of its own.</param>
    /// <returns>The service collection.</returns>
    /// <remarks>
    /// <para>
    /// The dialogs are registered only when the caller did not register its own, so a test supplies fakes first. The probe that tells where the
    /// editor tier of the key bindings applies is registered before <c>AddWorkbenchWpf</c>, which keeps what is there (see <see cref="SoundEditingFocus"/>).
    /// </para>
    /// <para>
    /// The contributor is one instance for the commands and the keys: two registrations would make two subscriptions to the view model.
    /// The undo history and its commands (<see cref="SoundToolUndoContributor"/>) and the agent bridge (<see cref="SoundToolAgentController"/>, off until the setting turns it on) are part of this root.
    /// </para>
    /// </remarks>
    public static IServiceCollection AddSoundTool(
        this IServiceCollection services,
        ISoundToolSettingsStore settings,
        string keyBindingsFile,
        string agentBridgeName = SoundToolAgentRules.BridgeName)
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
            "SoundTool",
            provider.GetService<ILogger<CommandFailureReporter>>()));

        AddAgent(services, agentBridgeName);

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

    // The bridge host is registered and starts nothing; the controller starts it when the setting AgentBridgeEnabled (off by default) says so. An agent reaches the commands of the
    // kinds Query and Action (see SoundToolAgentRules), and the rule is read from the catalog when the host is first needed, after every contributor has registered.
    private static void AddAgent(IServiceCollection services, string bridgeName)
    {
        services.AddAgentBridge(
            static provider => SoundToolAgentRules.Create(provider.GetRequiredService<CommandHost>()),
            _ => new AgentBridgeOptions { Name = bridgeName, Instructions = SoundToolAgentController.Instructions });

        services.AddSingleton<AgentBridgeUserRequest>();
        services.AddSingleton<SoundToolAgentController>();
    }

    private static CommandHostOptions CreateHostOptions(IServiceProvider provider)
        => new()
        {
            Dispatcher = provider.GetService<IUiDispatcher>(),
            ReportFault = static exception => s_logger.Error(exception, "A command or a surface of SoundTool failed.")
        };
}
