#nullable enable

using AvalonDock;
using Nickelony.Toolkit.KeyBindings.Wpf;
using NLog;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows;
using TombEditor.Notifications;
using TombEditor.Viewport;
using TombLib.Utils;
using TombLib.Workbench.Keys;
using TombLib.Workbench.Wpf.Commands;
using TombLib.Workbench.Wpf.Input;

namespace TombEditor.Commands;

/// <summary>
/// Brings the keyboard shortcuts of the editor to life: the key bindings are loaded (with the keys that the user changed, from <c>TombEditorKeyBindings.json</c>), the menus follow them, and a key
/// router sends the key presses of the main window and of the floating dock windows to them, through the gate that holds the key rules of the editor.
/// </summary>
/// <remarks>
/// <para>
/// <b>The only path of a key.</b> <c>MainWindow</c> calls <see cref="StartAsync"/> when it opens, and no other filter reads keys, so a key never runs twice. The
/// keys that the user saved in the XML configuration reach <c>TombEditorKeyBindings.json</c> once, at the start of the program (<c>HotkeyMigrationStartup</c>), and nothing reads or writes the
/// hotkey table of the configuration (<c>UI_Hotkeys</c>) any more.
/// </para>
/// <para>
/// <b>Three points of key handling.</b> A command runs on every repeat of a held key (holding a key raises the floor continuously), AltGr counts as
/// Ctrl+Alt (AltGr+E runs a command on a German or a Polish keyboard), and the virtual key of every press is read, so a key that is pressed while an accent is pending (an F-key, Delete, Escape, a letter)
/// still runs its command. <see cref="CreateKeyDownOptions"/> keeps the first two by turning off the router's IgnoreAutoRepeat and IgnoreAltGr filters. The third has no option: the Toolkit reads the key
/// that an accent processed, and host code that checks the key of an event itself uses <c>KeyEventArgsExtensions.GetPressedKey</c>, as the gate does.
/// </para>
/// </remarks>
/// <param name="bindings">Loads the key bindings.</param>
/// <param name="shortcuts">The texts of the shortcuts, which follow the key bindings.</param>
/// <param name="highlightKeys">The keys that end the highlight of a split, which follow the key bindings.</param>
/// <param name="failures">Shows the user a command that failed. It listens from its creation on, so it exists before the first key can run a command.</param>
/// <param name="focus">Tells whether the keyboard focus is outside a text input.</param>
/// <param name="viewport">What the 3D view shows, which decides what a key does.</param>
/// <param name="camera">The requests to the camera, which a key can end a preview with.</param>
/// <param name="notifications">Shows the user what is wrong with the keys, in an area that does not stop the work.</param>
internal sealed class TombEditorKeys(
    WorkbenchKeyBindingsFactory bindings,
    ShortcutTexts shortcuts,
    SplitHighlightKeys highlightKeys,
    CommandFailureReporter failures,
    IEditorFocusProbe focus,
    IViewportService viewport,
    ICameraRequests camera,
    INotificationService notifications)
{
    private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

    /// <summary>
    /// Creates the options with which the router reads the key-down events: the repeat of a held key runs its command again, and an AltGr press is a Ctrl+Alt chord.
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
    /// <param name="gate">The gate that holds the key rules of the editor.</param>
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
    /// <param name="window">The main window, whose key presses are routed.</param>
    /// <param name="scopes">The roots of the floating toolboxes, which are routed too (see <see cref="Attach"/>).</param>
    /// <param name="managers">The docking managers whose floating windows are routed too.</param>
    /// <returns>A task that ends when the shortcuts work. It never faults.</returns>
    public async Task StartAsync(Window window, IEnumerable<FrameworkElement> scopes, params DockingManager[] managers)
    {
        try
        {
            WorkbenchKeyBindings keys = await bindings.GetAsync();

            // The reporter works by being there.
            _ = failures;

            shortcuts.Attach(keys);
            highlightKeys.Attach(keys);

            var gateCamera = new KeyGateCamera(viewport, camera);
            var gate = new TombEditorKeyGate(() => gateCamera, keys, focus);
            WorkbenchKeyRouter router = CreateRouter(keys, gate);

            Attach(router, window, scopes, managers);

            window.Closed += (_, _) => router.Dispose();

            // A file that the store refused (not valid, a key that two commands share, unreadable now) leaves the default keys in force and every change unsaved until it is fixed.
            if (keys.RejectionReason is { } reason)
            {
                s_logger.Warn("The key file was refused: {0}", reason);
                notifications.Notify($"The keyboard shortcuts file was not read, so the default shortcuts apply and changes are not saved until it is fixed: {reason}", PopupType.Warning);
            }
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            s_logger.Error(exception, "The keyboard shortcuts could not be started.");
            notifications.Notify($"The keyboard shortcuts could not be started, so the keys do not work: {exception.Message}", PopupType.Error);
        }
    }
}
