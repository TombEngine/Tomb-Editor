using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using AvalonDock;
using DarkUI.WPF.AvalonDock;
using Nickelony.Toolkit.KeyBindings;
using Nickelony.Toolkit.KeyBindings.Wpf;
using TombLib.Workbench.Keys;

namespace TombLib.Workbench.Wpf.Input;

/// <summary>
/// Feeds the key presses of windows into <see cref="WorkbenchKeyBindings"/>: the window-level <c>PreviewKeyDown</c> chain with an
/// editor tier and a global tier, so a shortcut works from an editor and from a non-editor control alike.
/// </summary>
/// <remarks>
/// <para>
/// Every window that has input of its own takes part: the main window or root element, and each floating window of the dock.
/// <see cref="Attach"/> hooks one scope, and <see cref="AttachFloatingWindows"/> hooks the floating windows of a docking manager
/// as they appear (AvalonDock floating windows are top-level windows outside the host tab).
/// </para>
/// <para>
/// <see cref="AttachFloatingWindows"/> is the one mechanism for the floating windows, and it owns their key routing. It sees the
/// windows that a restored layout brings back as well as the ones the user drags out. The <c>AttachWindow</c> hook of the CodeKit
/// AvalonDock presenter reaches the same windows (also the restored ones) but is left unset for this duty, so a window is
/// attached once. Attaching the same scope twice is harmless anyway: it returns the first attachment.
/// </para>
/// <para>
/// The stroke is read in the preview phase, so a shortcut wins over the control that has the focus when a command can run, and
/// falls through to the control when none can. A key the dispatcher does not consume keeps its normal route, which keeps Alt,
/// F10, Tab and the arrow keys working in menus and text boxes. A chord in progress is abandoned by Escape and when the focus
/// leaves the scope. The double tap of a modifier and the mouse gestures (the middle button, the side buttons) go through the same
/// bindings.
/// </para>
/// <para>
/// The first scope also feeds the keyboard layout to the bindings, so shortcuts by position show the key that the layout in use
/// has at that place.
/// </para>
/// <para>
/// A host that has modes or controls that must stop a key before any command sees it gives the router a gate (<see cref="IWorkbenchKeyGate"/>). The gate runs for every key-down
/// event of every attached window, and it answers a <see cref="KeyGateDecision"/>: dispatch as usual, dispatch and let the key go on to the control, dispatch and consume the key whether or not a
/// command ran, leave the key to the control that has the focus, or consume it. A router with no gate dispatches every key. The gate sees key presses only: the double tap of a modifier and the mouse
/// gestures do not pass through it.
/// </para>
/// <para>
/// One key press is routed once. WPF can raise the events of one key message more than once when a native window is hosted: for the window that hosts it, for the inner source of a floating dock
/// window, and again when the hosted window gets the message and raises the key on the element that has the focus. A key that its command leaves unhandled would run the command each time, so the
/// router takes the first event of a message and leaves the others to the controls. An event that no message brought (a test, a synthetic event) is always routed.
/// </para>
/// </remarks>
public sealed class WorkbenchKeyRouter : IDisposable
{
    private const int WmKeyDown = 0x0100;
    private const int WmKeyUp = 0x0101;
    private const int WmSysKeyDown = 0x0104;
    private const int WmSysKeyUp = 0x0105;

    private readonly WorkbenchKeyBindings _bindings;
    private readonly KeyDownHandlingOptions? _keyDownOptions;
    private readonly IWorkbenchKeyGate? _gate;
    private readonly ModifierDoubleTapDetector _doubleTaps = new();
    private readonly List<Attachment> _attachments = [];
    private readonly List<IDisposable> _observations = [];

    private IDisposable? _layoutObservation;
    private KeyPress? _press;
    private bool _isObservingMessages;
    private bool _isDisposed;

    /// <summary>
    /// Initializes a new instance of the <see cref="WorkbenchKeyRouter"/> class.
    /// </summary>
    /// <param name="bindings">The key bindings that receive the presses.</param>
    /// <param name="keyDownOptions">
    /// Which key-down events the router hands to the bindings (auto-repeat, AltGr), or <see langword="null"/> for
    /// <see cref="KeyDownHandlingOptions.Default"/>: a held key runs its command once and an AltGr stroke is no Ctrl+Alt binding. A host whose
    /// commands repeat, or that binds Ctrl+Alt deliberately, passes its own options.
    /// </param>
    /// <param name="gate">
    /// The rule that decides before the bindings see a key-down event, or <see langword="null"/> for none: every key is dispatched. See <see cref="IWorkbenchKeyGate"/>.
    /// </param>
    public WorkbenchKeyRouter(WorkbenchKeyBindings bindings, KeyDownHandlingOptions? keyDownOptions = null, IWorkbenchKeyGate? gate = null)
    {
        _bindings = bindings;
        _keyDownOptions = keyDownOptions;
        _gate = gate;
    }

    /// <summary>
    /// Routes the key presses of a window or root element to the bindings.
    /// </summary>
    /// <param name="scope">The element whose preview events carry the presses, usually a window.</param>
    /// <returns>The handle that detaches the scope.</returns>
    public IDisposable Attach(FrameworkElement scope)
    {
        ObjectDisposedException.ThrowIf(_isDisposed, this);

        if (_attachments.Find(existing => ReferenceEquals(existing.Scope, scope)) is { } attached)
            return attached;

        // The messages of the thread, seen before WPF raises any event of them. The event belongs to the thread that subscribes, which is the one of the scopes.
        if (!_isObservingMessages)
        {
            _isObservingMessages = true;
            ComponentDispatcher.ThreadFilterMessage += ObserveMessage;
        }

        // The key bindings see every stroke of the window first, so a shortcut works in a list or a tree as well as in an editor.
        scope.PreviewKeyDown += HandleKeyDown;

        // The release of a key completes the double tap of a modifier, and a press of a mouse button is a gesture. The gesture is read as
        // it bubbles, after the editor put the caret under the pointer, because the command of the gesture acts at the caret.
        scope.PreviewKeyUp += HandleKeyUp;
        scope.MouseDown += HandleMouseDown;

        IDisposable chordCancellation = _bindings.Dispatcher.CancelPendingChordOnFocusLoss(scope);

        _layoutObservation ??= _bindings.ObserveLayout(new KeyLayoutSource(scope));

        var attachment = new Attachment(this, scope, chordCancellation);

        _attachments.Add(attachment);

        return attachment;
    }

    /// <summary>
    /// Routes the key presses of the floating windows of a docking manager, as they are created or restored.
    /// </summary>
    /// <param name="manager">The docking manager.</param>
    /// <returns>
    /// The handle that stops the observation, so a window that appears afterwards is not attached. Disposing the router stops it too.
    /// </returns>
    /// <remarks>
    /// A window is attached once and detaches itself when it closes.
    /// </remarks>
    public IDisposable AttachFloatingWindows(DockingManager manager)
    {
        ObjectDisposedException.ThrowIf(_isDisposed, this);

        IDisposable observation = DockFloatingWindows.Observe(manager, window =>
        {
            if (_isDisposed)
                return;

            IDisposable attachment = Attach(window);

            window.Closed += (_, _) => attachment.Dispose();
        });

        _observations.Add(observation);

        return observation;
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (_isDisposed)
            return;

        _isDisposed = true;

        foreach (IDisposable observation in _observations)
            observation.Dispose();

        _observations.Clear();

        foreach (Attachment attachment in _attachments.ToArray())
            attachment.Dispose();

        _layoutObservation?.Dispose();
        _layoutObservation = null;

        if (_isObservingMessages)
            ComponentDispatcher.ThreadFilterMessage -= ObserveMessage;
    }

    private void ObserveMessage(ref MSG message, ref bool handled)
        => _press = message.message is WmKeyDown or WmKeyUp or WmSysKeyDown or WmSysKeyUp ? new KeyPress() : null;

    // Routes the event of a key unless the key message that brought it has been routed.
    private void RouteOnce(KeyEventArgs e, Action<KeyEventArgs> route)
    {
        KeyPress? press = _press;

        if (press is { IsRouted: true })
            return;

        if (press is not null)
            press.IsRouted = true;

        try
        {
            route(e);
        }
        finally
        {
            // A command can handle other messages before it returns, such as one that shows a dialog, and the hosted window gets the message of this press only after that.
            _press = press;
        }
    }

    private void HandleKeyDown(object sender, KeyEventArgs e)
        => RouteOnce(e, RouteKeyDown);

    private void HandleKeyUp(object sender, KeyEventArgs e)
        => RouteOnce(e, RouteKeyUp);

    private void RouteKeyDown(KeyEventArgs e)
    {
        // Every key reaches the detector, so a key between the two taps of a modifier breaks the double tap.
        _doubleTaps.HandleKeyDown(e);

        // The gate of the host decides first, so a mode of the host stops a key before a chord or a command sees it.
        KeyGateDecision decision = _gate?.Check(e) ?? KeyGateDecision.Dispatch;

        if (decision is KeyGateDecision.Ignore)
            return;

        if (decision is KeyGateDecision.Handle)
        {
            e.Handled = true;

            return;
        }

        // Escape abandons a chord in progress; the package never times one out. GetPressedKey reads the key behind Key.DeadCharProcessed, which
        // WPF reports for every key pressed while a dead-key accent is pending.
        if (e.GetPressedKey() == Key.Escape && _bindings.HasPendingChord)
        {
            _bindings.CancelPendingChord();
            e.Handled = true;

            return;
        }

        bool hadPendingChord = _bindings.HasPendingChord;
        KeyStrokeDispatchOutcome outcome = _bindings.Dispatcher.HandleKeyDown(e, context: null, _keyDownOptions);

        // A key that only ran its command (a gate that passes it on) goes on to the control. A key that a chord took is the chord's: the stroke that starts or continues it, the stroke that breaks it,
        // and the stroke that completes it (a stroke that ran "Ctrl+K, Delete" must not also delete in the control).
        bool consumed = decision is KeyGateDecision.DispatchAndPassOn
            ? outcome is KeyStrokeDispatchOutcome.Pending or KeyStrokeDispatchOutcome.Abandoned || (hadPendingChord && outcome is KeyStrokeDispatchOutcome.Dispatched)
            : outcome != KeyStrokeDispatchOutcome.NotHandled;

        if (consumed || decision is KeyGateDecision.DispatchAndHandle)
            e.Handled = true;
    }

    private void RouteKeyUp(KeyEventArgs e)
    {
        if (_doubleTaps.HandleKeyUp(e) is { } stroke)
            _bindings.Dispatch(stroke);
    }

    private void HandleMouseDown(object sender, MouseButtonEventArgs e)
    {
        _doubleTaps.HandleOtherInput();

        if (_bindings.Dispatcher.HandleMouseDown(e, context: null) != KeyStrokeDispatchOutcome.NotHandled)
            e.Handled = true;
    }

    private void Detach(Attachment attachment, FrameworkElement scope)
    {
        scope.PreviewKeyDown -= HandleKeyDown;
        scope.PreviewKeyUp -= HandleKeyUp;
        scope.MouseDown -= HandleMouseDown;

        _attachments.Remove(attachment);
    }

    // One key message of the thread.
    private sealed class KeyPress
    {
        public bool IsRouted { get; set; }
    }

    private sealed class Attachment(WorkbenchKeyRouter router, FrameworkElement scope, IDisposable chordCancellation) : IDisposable
    {
        private bool _isDisposed;

        public FrameworkElement Scope => scope;

        public void Dispose()
        {
            if (_isDisposed)
                return;

            _isDisposed = true;
            chordCancellation.Dispose();
            router.Detach(this, scope);
        }
    }
}
