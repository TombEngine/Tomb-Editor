#nullable enable

using AvalonDock;
using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.KeyBindings.Wpf;
using NLog;
using System;
using System.Threading.Tasks;
using System.Windows;
using TombEditor.Composition;
using TombLib.Workbench.Keys;
using TombLib.Workbench.Wpf.Input;

namespace TombEditor.Commands;

/// <summary>
/// Brings the keyboard shortcuts of the editor to life: the key bindings are loaded (with the keys that the user changed, from <c>TombEditorKeyBindings.json</c>), the menus follow them, and a key
/// router sends the key presses of the main window and of the floating dock windows to them, through the gate that holds the rules of the old key filter.
/// </summary>
/// <remarks>
/// <para>
/// <b>The only path of a key.</b> <c>MainWindow</c> calls <see cref="StartAsync"/> when it opens, and the old thread filter (<c>MainWindow.Hotkeys.cs</c>) is gone, so a key never runs twice. The
/// keys that the user saved in the XML configuration reach <c>TombEditorKeyBindings.json</c> once, at the start of the program (<c>HotkeyMigrationStartup</c>), and nothing reads or writes the
/// hotkey table of the configuration (<c>UI_Hotkeys</c>) any more.
/// </para>
/// <para>
/// <b>The three points of the old filter that the router keeps (DECISIONS H.21).</b> The old filter ran on every repeat of a held key (holding a key raised the floor continuously), it counted AltGr as
/// Ctrl+Alt (AltGr+E ran a command on a German or a Polish keyboard), and it read the virtual key of every press, so a key that is pressed while an accent is pending (an F-key, Delete, Escape, a letter)
/// still ran its command. <see cref="CreateKeyDownOptions"/> turns the first two off. The third has no option: the Toolkit reads the key that an accent processed (Toolkit 83.10), and host
/// code that checks the key of an event itself uses <c>KeyEventArgsExtensions.GetPressedKey</c>, as the gate does (DECISIONS H.24).
/// </remarks>
public static class TombEditorKeys
{
    private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

    /// <summary>
    /// Creates the options with which the router reads the key-down events: the repeat of a held key runs its command again, and an AltGr press is a Ctrl+Alt chord, as in the old key filter.
    /// </summary>
    /// <returns>The options.</returns>
    public static KeyDownHandlingOptions CreateKeyDownOptions()
        => new()
        {
            IgnoreAutoRepeat = false,
            IgnoreAltGr = false
        };

    /// <summary>
    /// Creates the router of the editor over the key bindings, with the options and the gate of the editor.
    /// </summary>
    /// <param name="keys">The key bindings.</param>
    /// <param name="gate">The gate that holds the rules of the old key filter.</param>
    /// <returns>The router, with no window attached.</returns>
    public static WorkbenchKeyRouter CreateRouter(WorkbenchKeyBindings keys, IWorkbenchKeyGate gate)
        => new(keys, CreateKeyDownOptions(), gate);

    /// <summary>
    /// Attaches a router to the main window and to the floating windows of the docking managers.
    /// </summary>
    /// <param name="router">The router.</param>
    /// <param name="window">The main window.</param>
    /// <param name="managers">The docking managers whose floating windows are part of the main window.</param>
    public static void Attach(WorkbenchKeyRouter router, Window window, params DockingManager[] managers)
    {
        router.Attach(window);

        foreach (DockingManager manager in managers)
            router.AttachFloatingWindows(manager);
    }

    /// <summary>
    /// Loads the key bindings and attaches them to the window. A failure is logged and the editor works with its menus and buttons.
    /// </summary>
    /// <param name="provider">The services.</param>
    /// <param name="window">The main window, whose key presses are routed.</param>
    /// <param name="managers">The docking managers whose floating windows are routed too.</param>
    /// <returns>A task that ends when the shortcuts work. It never faults.</returns>
    public static async Task StartAsync(IServiceProvider provider, Window window, params DockingManager[] managers)
    {
        try
        {
            WorkbenchKeyBindings keys = await provider.GetRequiredService<WorkbenchKeyBindingsFactory>().GetAsync();

            provider.GetRequiredService<ShortcutTexts>().Attach(keys);
            provider.GetRequiredService<SplitHighlightKeys>().Attach(keys);

            // The reporter listens from its creation on, so it exists before the first key can run a command.
            _ = provider.GetRequiredService<CommandFailureReporter>();

            var accessor = provider.GetRequiredService<EditorAccessor>();
            var gate = new TombEditorKeyGate(() => accessor.IsAvailable ? accessor.Current : null, keys, provider.GetRequiredService<IEditorFocusProbe>());
            WorkbenchKeyRouter router = CreateRouter(keys, gate);

            Attach(router, window, managers);

            window.Closed += (_, _) => router.Dispose();
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            s_logger.Error(exception, "The keyboard shortcuts could not be started.");
        }
    }
}
