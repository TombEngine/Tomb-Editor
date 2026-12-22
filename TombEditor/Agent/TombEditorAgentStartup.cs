#nullable enable

using Microsoft.Extensions.DependencyInjection;
using NLog;
using System;
using System.Threading.Tasks;
using System.Windows;
using TombEditor.Composition;
using TombLib.Workbench.AgentBridge;
using TombLib.Workbench.Wpf.AgentBridge;

namespace TombEditor.Agent;

/// <summary>
/// Starts the agent bridge of Tomb Editor once the main window is on the screen, when the user turned it on, and stops it when the window closes.
/// </summary>
public static class TombEditorAgentStartup
{
    private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

    /// <summary>
    /// Starts the bridge, the session that tells when an agent connects, the backup of the level at the start of a session and the journal of the steps of a session. A failure is
    /// logged and the editor works without the bridge.
    /// </summary>
    /// <param name="provider">The services.</param>
    /// <param name="window">The main window.</param>
    public static void Start(IServiceProvider provider, Window window)
    {
        try
        {
            AgentToolController controller = StartBridge(provider);

            // A window that should serve and does not (its start failed, or the settings file could not be read) tries again when it is activated.
            window.Activated += (_, _) => controller.NotifyActivated();

            window.Closed += (_, _) => _ = StopAsync(controller);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            s_logger.Error(exception, "The agent bridge could not be started.");
        }
    }

    /// <summary>
    /// The part of <see cref="Start"/> that needs no window: the backup of the level, the journal of the steps of an agent, the session, the level file in the list of the running instances, the watcher of the agent
    /// settings file and the bridge itself. Call it on the UI thread.
    /// </summary>
    /// <param name="provider">The services.</param>
    /// <returns>The controller of the bridge, which the caller stops.</returns>
    internal static AgentToolController StartBridge(IServiceProvider provider)
    {
        var controller = provider.GetRequiredService<AgentToolController>();

        // The backup of the level and the journal of the steps of an agent follow the session from its first start on.
        var session = provider.GetRequiredService<TombEditorAgentSession>();

        _ = provider.GetRequiredService<TombEditorAgentSessionBackup>();
        provider.GetRequiredService<TombEditorAgentSteps>().Follow(session);
        session.Attach();

        // The entry of this window in the list of the running instances names its level from the first write on.
        if (provider.GetRequiredService<EditorAccessor>() is { IsAvailable: true } editor)
            FollowLevelFile(controller.Bridge, editor.Current);

        // The agent settings file of the suite is shared with the other tools and the other windows: their writes reach this window through the watcher.
        controller.Settings.StartWatching();
        controller.Start();

        return controller;
    }

    // The list of the running instances shows the level file of this window, so an agent can tell two editors apart. A new level has no file until it is saved.
    private static void FollowLevelFile(AgentBridgeHost bridge, Editor editor)
    {
        void Update()
            => bridge.Document = editor.Level?.Settings.LevelFilePath is { Length: > 0 } path ? path : null;

        Update();

        editor.EditorEventRaised += change =>
        {
            if (change is Editor.LevelChangedEvent or Editor.LevelFileNameChangedEvent)
                Update();
        };
    }

    private static async Task StopAsync(AgentToolController controller)
    {
        try
        {
            await controller.StopAsync();
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            s_logger.Warn(exception, "The agent bridge did not stop cleanly.");
        }
    }
}
