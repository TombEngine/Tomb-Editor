#nullable enable

using Microsoft.Extensions.DependencyInjection;
using NLog;
using System;
using System.Threading.Tasks;
using System.Windows;
using TombLib.Workbench.Keys;
using TombLib.Workbench.Wpf.Commands;
using TombLib.Workbench.Wpf.Input;
using WadTool.Commands;

namespace WadTool.Composition;

/// <summary>
/// Brings the keyboard shortcuts to life: the key bindings are loaded (with the overrides of the user from <c>WadToolKeyBindings.json</c>), the menus follow them, and the
/// router sends the key presses of the window to them.
/// </summary>
public static class WadToolKeys
{
    private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

    /// <summary>Loads the key bindings and attaches them to the window. A failure is logged and the program works with its menus and buttons.</summary>
    /// <param name="provider">The services.</param>
    /// <param name="window">The window whose key presses are routed.</param>
    /// <returns>A task that ends when the shortcuts work. It never faults.</returns>
    public static async Task StartAsync(IServiceProvider provider, Window window)
    {
        try
        {
            WorkbenchKeyBindings keys = await provider.GetRequiredService<WorkbenchKeyBindingsFactory>().GetAsync();

            provider.GetRequiredService<ShortcutTexts>().Attach(keys);

            // The router keeps its defaults: a held key does not repeat the command, and AltGr is not Ctrl+Alt (DECISIONS-SUITE G.18). Once the router takes its options
            // (KeyDownHandlingOptions, with the TombEditor pilot), they are passed here, so the choice is visible in the code.
            var router = new WorkbenchKeyRouter(keys);
            IDisposable attachment = router.Attach(window);

            window.Closed += (_, _) =>
            {
                attachment.Dispose();
                router.Dispose();
            };
        }
        catch (Exception exception)
        {
            s_logger.Error(exception, "The keyboard shortcuts could not be started.");
        }
    }
}
