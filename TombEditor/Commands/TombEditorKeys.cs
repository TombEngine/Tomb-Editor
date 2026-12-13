#nullable enable

using AvalonDock;
using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.KeyBindings.Wpf;
using NLog;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows;
using TombEditor.Composition;
using TombLib.Utils;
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
    /// Attaches a router to the main window, to scopes of their own, and to the floating windows of the docking managers.
    /// </summary>
    /// <param name="router">The router.</param>
    /// <param name="window">The main window.</param>
    /// <param name="scopes">
    /// The roots of content that live in a popup with no parent, such as the floating tool palette: a routed key event stops at the root of a popup, so a key pressed with the focus in one never
    /// reaches the window. They are detached when the router is disposed.
    /// </param>
    /// <param name="managers">The docking managers whose floating windows are part of the main window.</param>
    public static void Attach(WorkbenchKeyRouter router, Window window, IEnumerable<FrameworkElement> scopes, params DockingManager[] managers)
    {
        router.Attach(window);

        foreach (FrameworkElement scope in scopes)
            router.Attach(scope);

        foreach (DockingManager manager in managers)
            router.AttachFloatingWindows(manager);
    }

    /// <summary>
    /// Loads the key bindings and attaches them to the window. A failure reaches the user, and the editor works with its menus and buttons.
    /// </summary>
    /// <param name="provider">The services.</param>
    /// <param name="window">The main window, whose key presses are routed.</param>
    /// <param name="scopes">The roots of the floating toolboxes, which are routed too (see <see cref="Attach"/>).</param>
    /// <param name="managers">The docking managers whose floating windows are routed too.</param>
    /// <returns>A task that ends when the shortcuts work. It never faults.</returns>
    public static async Task StartAsync(IServiceProvider provider, Window window, IEnumerable<FrameworkElement> scopes, params DockingManager[] managers)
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

            Attach(router, window, scopes, managers);

            window.Closed += (_, _) => router.Dispose();

            // A file that the store refused (not valid, a key that two commands share, unreadable now) leaves the default keys in force and every change unsaved until it is fixed.
            if (provider.GetService<SharedKeyBindingOverrideStore>()?.RejectionReason is { } reason)
            {
                s_logger.Warn("The key file was refused: {0}", reason);
                Notify(provider, $"The keyboard shortcuts file was not read, so the default shortcuts apply and changes are not saved until it is fixed: {reason}", PopupType.Warning);
            }
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            s_logger.Error(exception, "The keyboard shortcuts could not be started.");
            Notify(provider, $"The keyboard shortcuts could not be started, so the keys do not work: {exception.Message}", PopupType.Error);
        }
    }

    // A message in the area of the editor that does not stop the user; with no editor yet there is nobody to tell, and the log has it.
    private static void Notify(IServiceProvider provider, string message, PopupType type)
    {
        var accessor = provider.GetService<EditorAccessor>();

        if (accessor is { IsAvailable: true })
            accessor.Current.SendMessage(message, type);
    }
}
