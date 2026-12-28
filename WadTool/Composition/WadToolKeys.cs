#nullable enable

using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.KeyBindings;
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

    /// <summary>
    /// Tells whether a command can start with a key that an extension would like: one with Ctrl or Alt that a text field does not use, or a function key. The keys of the commands work in the
    /// whole window, so any other key would not reach a text field.
    /// </summary>
    /// <param name="stroke">The key.</param>
    /// <returns><see langword="true"/> when it can.</returns>
    public static bool CanBeKeyOfExtension(KeyStroke stroke)
        => stroke.Key is >= KeyCode.F1 and <= KeyCode.F24
            || stroke.Modifiers.HasFlag(KeyModifiers.Alt)
            || (stroke.Modifiers.HasFlag(KeyModifiers.Control) && !IsKeyOfTextField(stroke));

    // Shift extends the selection of the text with the keys that move the cursor, and has no use with the letters.
    private static bool IsKeyOfTextField(KeyStroke stroke) => stroke.Key switch
    {
        KeyCode.A or KeyCode.C or KeyCode.V or KeyCode.X or KeyCode.Y or KeyCode.Z => stroke.Modifiers is KeyModifiers.Control,
        KeyCode.Left or KeyCode.Right or KeyCode.Up or KeyCode.Down or KeyCode.Home or KeyCode.End or KeyCode.Insert or KeyCode.Delete or KeyCode.Backspace => true,
        _ => false
    };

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

            // The router keeps its defaults: a held key does not repeat the command, and AltGr is not Ctrl+Alt. A host that needs other behavior passes
            // KeyDownHandlingOptions to the router, as Tomb Editor does, so the choice is visible in the code.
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
