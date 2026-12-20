#nullable enable

using Microsoft.Extensions.DependencyInjection;
using NLog;
using SoundTool.ViewModels;
using System;
using System.Threading.Tasks;
using System.Windows;
using TombLib.Workbench.AgentBridge;
using TombLib.Workbench.Wpf.AgentBridge;

namespace SoundTool.Composition;

/// <summary>
/// What starts once the window is on the screen: the keyboard shortcuts, and the agent bridge when the user turned it on.
/// </summary>
public static class SoundToolStartup
{
    private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

    /// <summary>
    /// Starts the shortcuts and the agent bridge. A failure of either is logged and the program works without it.
    /// </summary>
    /// <param name="provider">The services.</param>
    /// <param name="window">The main window.</param>
    /// <returns>A task that ends when the shortcuts work. It never faults.</returns>
    public static async Task StartAsync(IServiceProvider provider, Window window)
    {
        StartAgentBridge(provider, window);

        await SoundToolKeys.StartAsync(provider, window);
    }

    private static void StartAgentBridge(IServiceProvider provider, Window window)
    {
        try
        {
            var controller = provider.GetRequiredService<AgentToolController>();

            // The entry of this window in the list of the running instances names its catalog from the first write on.
            FollowCatalogFile(controller.Bridge, provider.GetRequiredService<MainViewModel>());

            // The agent settings file of the suite is shared with the other tools: their writes reach this window through the watcher.
            controller.Settings.StartWatching();
            controller.Start();

            // A window that should serve and does not (its start failed, or the settings file could not be read) tries again when it is activated.
            window.Activated += (_, _) => controller.NotifyActivated();

            window.Closed += (_, _) => _ = StopAsync(controller);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            s_logger.Error(exception, "The agent bridge could not be started.");
        }
    }

    // The list of the running instances shows the catalog of this window, so an agent can tell two SoundTools apart. The title changes with the file of the catalog.
    private static void FollowCatalogFile(AgentBridgeHost bridge, MainViewModel model)
    {
        bridge.Document = model.CurrentArchive;

        model.PropertyChanged += (_, change) =>
        {
            if (change.PropertyName == nameof(MainViewModel.Title))
                bridge.Document = model.CurrentArchive;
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
