#nullable enable

using Microsoft.Extensions.DependencyInjection;
using NLog;
using SoundTool.Agent;
using System;
using System.Threading.Tasks;
using System.Windows;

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
            var controller = provider.GetRequiredService<SoundToolAgentController>();

            controller.Start();

            window.Closed += (_, _) => _ = StopAsync(controller);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            s_logger.Error(exception, "The agent bridge could not be started.");
        }
    }

    private static async Task StopAsync(SoundToolAgentController controller)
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
