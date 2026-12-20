#nullable enable

using Microsoft.Extensions.DependencyInjection;
using NLog;
using System;
using System.Threading.Tasks;
using System.Windows;
using TombLib.Workbench.Wpf.AgentBridge;

namespace WadTool.Composition;

/// <summary>
/// What starts once the window is on the screen: the keyboard shortcuts, and the agent bridge when the user turned it on.
/// </summary>
public static class WadToolStartup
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

        await WadToolKeys.StartAsync(provider, window);
    }

    private static void StartAgentBridge(IServiceProvider provider, Window window)
    {
        try
        {
            var controller = provider.GetRequiredService<AgentToolController>();

            // The agent settings file of the suite is shared with the other tools and the other windows: their writes reach this window through the watcher.
            controller.Settings.StartWatching();
            controller.Start();

            // A window that should serve and does not (the window that served has closed) tries again when it is activated.
            window.Activated += (_, _) => controller.NotifyActivated();

            window.Closed += (_, _) => _ = StopAsync(controller);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            s_logger.Error(exception, "The agent bridge could not be started.");
        }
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
