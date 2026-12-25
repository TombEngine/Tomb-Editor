#nullable enable

using DrawingPoint = System.Drawing.Point;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using TombLib.Graphics;
using TombLib.Input;
using TombLib.Services;
using TombLib.WPF.Input;

namespace TombLib.WPF.Controls.Rendering;

public partial class RenderingPanel
{
    protected PointerButtons PressedButtons { get; private set; }
    private DrawingPoint _navigationOrigin;
    private bool _manualCapture;
    private bool _mouseInside;
    private bool _eatCharMessages;

    // The key message that WPF has routed as events of this panel and that has not reached the native window yet.
    private (int Message, IntPtr WParam, IntPtr LParam)? _routedKey;

    /// <summary>Raised after the renderer processes a native mouse press.</summary>
    public new event EventHandler<PointerEventArgs>? MouseDown;

    /// <summary>Raised after the renderer processes a native mouse release.</summary>
    public new event EventHandler<PointerEventArgs>? MouseUp;

    /// <summary>Raised after the renderer processes a double click.</summary>
    public event EventHandler<PointerEventArgs>? MouseDoubleClick;

    protected static EditorKey ModifierKeys => KeyboardState.ModifierKeys;

    /// <summary>Moves keyboard focus to the native viewport.</summary>
    public new bool Focus()
    {
        // Reentering during capture must not bounce focus through WPF and cancel the native drag.
        if (Focused && Capture)
            return true;

        Keyboard.Focus(this);
        if (_windowHandle != IntPtr.Zero)
            SetFocus(_windowHandle);

        return true;
    }

    /// <summary>Ends a gesture without treating an interrupted drag as a click or a drop.</summary>
    protected virtual void OnPointerCanceled() { }

    /// <summary>Ends modes that capture the mouse independently of a button press.</summary>
    protected virtual void OnCaptureInterrupted() { }

    protected void FocusOnHover()
    {
        if (!Focused && IsOwnerActive && HoverFocus.MayTake(this))
            Focus();
    }

    protected virtual void OnMouseEnter(EventArgs e) { }
    protected virtual void OnMouseLeave(EventArgs e) { }

    protected void ClearGizmoHover(BaseGizmo? gizmo)
    {
        // A captured drag can continue outside the viewport.
        if (gizmo?.GizmoUpdateHoverEffect(null) == true)
            Invalidate();
    }

    /// <summary>Release capture only when this handle owns the current drag.</summary>
    protected void CancelGizmoDrag(BaseGizmo? gizmo)
    {
        if (gizmo?.MouseUp() == true)
        {
            CancelPointer();
            Invalidate();
        }

        ClearGizmoHover(gizmo);
    }

    protected virtual void OnMouseMove(PointerEventArgs e) { }
    protected virtual void OnMouseWheel(PointerEventArgs e) { }

    protected virtual void OnMouseDown(PointerEventArgs e)
    {
        _navigationOrigin = e.Location;
        MouseDown?.Invoke(this, e);
    }

    protected virtual void OnMouseUp(PointerEventArgs e)
    {
        // Resume navigation from the release point when another button remains down.
        _navigationOrigin = e.Location;
        MouseUp?.Invoke(this, e);
    }

    /// <summary>Returns normalized camera motion since the last navigation move or button transition.</summary>
    protected Vector2 NavigationDelta(DrawingPoint location, bool wrap = false)
    {
        var previous = _navigationOrigin;
        _navigationOrigin = location;
        return wrap ? WarpMouseCursor(location, previous) : Delta(location, previous);
    }

    protected virtual void OnMouseDoubleClick(PointerEventArgs e) => MouseDoubleClick?.Invoke(this, e);
    protected virtual void OnKeyDown(EditorKeyEventArgs e) { }
    protected virtual void OnKeyUp(EditorKeyEventArgs e) { }

    /// <inheritdoc/>
    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        RememberRoutedKey();
        base.OnPreviewKeyDown(e);
    }

    /// <inheritdoc/>
    protected override void OnPreviewKeyUp(KeyEventArgs e)
    {
        RememberRoutedKey();
        base.OnPreviewKeyUp(e);
    }

    // While the native window has the focus of an active window, WPF raises the key events of a message on the panel before the message is dispatched to the native window. The panel must not
    // raise them a second time, or every command that leaves its key unhandled runs twice. The message is kept and no flag, because a command can open a dialog that handles other keys first.
    private void RememberRoutedKey()
    {
        MSG message = ComponentDispatcher.CurrentKeyboardMessage;

        if (message.hwnd != IntPtr.Zero && message.hwnd == _windowHandle)
            _routedKey = (message.message, message.wParam, message.lParam);
    }

    private bool TakeRoutedKey(int message, IntPtr wParam, IntPtr lParam)
    {
        bool isRouted = _routedKey == (message, wParam, lParam);
        _routedKey = null;

        return isRouted;
    }

    private bool CanReceiveInput => !_disposing && IsVisible && IsEnabled;

    protected override IntPtr WndProc(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        // Queued input can still reach the child HWND after a view switch.
        if ((message is >= 0x0100 and <= 0x0107 or >= 0x0200 and <= 0x020A) && !CanReceiveInput)
        {
            handled = true;
            return IntPtr.Zero;
        }

        switch (message)
        {
            case 0x000F:
                ValidateRect(hwnd, IntPtr.Zero);
                Invalidate();
                handled = true;
                break;
            case 0x0005:
                OnResize(EventArgs.Empty);
                break;
            case 0x0046:
                IntPtr result = base.WndProc(hwnd, message, wParam, lParam, ref handled);

                PlaceInView(lParam);

                return result;
            case 0x0014:
                handled = true;
                return new IntPtr(1);
            case 0x0020:
                PointerState.ApplyCursor(Cursor);
                handled = true;
                return new IntPtr(1);
            case 0x0008:
                _eatCharMessages = false;
                CancelPointer();
                OnLostFocus(EventArgs.Empty);
                break;
            case 0x001F: // WM_CANCELMODE
                CancelPointer();

                if (!_disposing)
                    OnCaptureInterrupted();

                break;
            case 0x0215: // WM_CAPTURECHANGED
                // An intentional release clears the manual flag before Windows calls back.
                bool interrupted = _manualCapture;
                _manualCapture = false;
                CancelPressedButtons();

                if (interrupted && !_disposing)
                    OnCaptureInterrupted();

                break;
            case 0x0100:
            case 0x0104:
                // TranslateMessage has made the character message of the key already, so it is eaten while the key is dispatched too (a command that pumps messages, such as one that opens a
                // modal dialog, delivers it from inside the dispatch), and afterwards only if the key was handled: or the default procedure of the window beeps for Alt and a letter,
                // as HwndSource avoids with its own flag.
                // The ones in the queue are taken out of it meanwhile, because WPF gives them to the element with the focus before they reach this window: Enter in the command palette pressed the
                // default button of the dialog that it had just opened.
                List<MSG> characters = TakeCharMessages(hwnd);

                _eatCharMessages = true;
                DispatchKey((int)wParam, true, TakeRoutedKey(message, wParam, lParam), ref handled);
                _eatCharMessages = handled;

                if (!handled)
                    ReturnCharMessages(characters);

                break;
            case 0x0101:
            case 0x0105:
                _eatCharMessages = false;
                DispatchKey((int)wParam, false, TakeRoutedKey(message, wParam, lParam), ref handled);
                break;
            case 0x0102:
            case 0x0103:
            case 0x0106:
            case 0x0107:
                if (_eatCharMessages)
                {
                    handled = true;

                    return IntPtr.Zero;
                }

                break;
            case 0x0200:
                EnterMouse(hwnd);
                OnMouseMove(CreateMouseArgs(wParam, lParam));
                handled = true;
                break;
            case 0x0201:
            case 0x0204:
            case 0x0207:
                BeginPress(hwnd, ButtonForMessage(message), wParam, lParam, false);
                handled = true;
                break;
            case 0x0202:
            case 0x0205:
            case 0x0208:
                EndPress(ButtonForMessage(message - 1), wParam, lParam);
                handled = true;
                break;
            case 0x0203:
            case 0x0206:
            case 0x0209:
                BeginPress(hwnd, ButtonForMessage(message - 2), wParam, lParam, true);
                handled = true;
                break;
            case 0x020A:
                var screenPoint = new NativePoint { X = (short)(long)lParam, Y = (short)((long)lParam >> 16) };
                ScreenToClient(hwnd, ref screenPoint);
                OnMouseWheel(new PointerEventArgs(PointerButtons.None, 0, screenPoint.X, screenPoint.Y, (short)((long)wParam >> 16)));
                handled = true;
                break;
            case 0x02A3:
                _mouseInside = false;
                OnMouseLeave(EventArgs.Empty);
                handled = true;
                break;
        }

        return base.WndProc(hwnd, message, wParam, lParam, ref handled);
    }

    // Takes the character messages of the key that is dispatched out of the queue of the window. The ranges leave out the key messages between them.
    private static List<MSG> TakeCharMessages(IntPtr hwnd)
    {
        List<MSG> characters = [];

        while (PeekMessage(out MSG message, hwnd, 0x0102, 0x0103, 1) || PeekMessage(out message, hwnd, 0x0106, 0x0107, 1))
            characters.Add(message);

        return characters;
    }

    private static void ReturnCharMessages(List<MSG> characters)
    {
        foreach (MSG character in characters)
            _ = PostMessage(character.hwnd, (uint)character.message, character.wParam, character.lParam);
    }

    private void BeginPress(IntPtr hwnd, PointerButtons button, IntPtr state, IntPtr point, bool doubleClick)
    {
        // Focusing the WPF host again redirects focus through the parent HWND
        // and can send WM_KILLFOCUS halfway through a multi-button drag.
        if (PressedButtons == PointerButtons.None && !Focused)
            Focus();

        if (_windowHandle != hwnd || !CanReceiveInput)
            return;

        if (!Capture)
            SetCapture(hwnd);

        PressedButtons |= button;
        var args = CreateMouseArgs(state, point, button, doubleClick ? 2 : 1);

        // Windows sends the double-click message in place of the second button down.
        OnMouseDown(args);

        // A press handler may have opened a dialog or transferred capture.
        if (doubleClick && !_disposing && _windowHandle == hwnd && (PressedButtons & button) != 0)
            OnMouseDoubleClick(args);
    }

    private void EndPress(PointerButtons button, IntPtr state, IntPtr point)
    {
        // A release can arrive after focus or capture has already moved to another window.
        if ((PressedButtons & button) == 0)
            return;

        PressedButtons &= ~button;

        // ReleaseCapture synchronously sends WM_CAPTURECHANGED.
        if (PressedButtons == PointerButtons.None && !_manualCapture && Capture)
            ReleaseCapture();

        OnMouseUp(CreateMouseArgs(state, point, button));
    }

    /// <summary>Releases capture and discards pending button releases for the interrupted gesture.</summary>
    protected void CancelPointer()
    {
        _manualCapture = false;

        if (Capture)
            ReleaseCapture();

        CancelPressedButtons();
    }

    private void CancelPressedButtons()
    {
        if (PressedButtons == PointerButtons.None)
            return;

        PressedButtons = PointerButtons.None;

        if (!_disposing)
            OnPointerCanceled();
    }

    private void EnterMouse(IntPtr hwnd)
    {
        if (_mouseInside)
            return;

        _mouseInside = true;
        var tracking = new MouseTracking { Size = (uint)Marshal.SizeOf<MouseTracking>(), Flags = 2, Window = hwnd };
        TrackMouseEvent(ref tracking);
        OnMouseEnter(EventArgs.Empty);
    }

    private void DispatchKey(int virtualKey, bool pressed, bool isRouted, ref bool handled)
    {
        // The viewport can keep the Windows focus while the user types in a text input or in a popup, such as the command palette, which never takes the Windows focus:
        // the key is that element's, and the viewport does not act on it.
        if (!HoverFocus.MayTake(this) && Keyboard.FocusedElement is UIElement focused && PresentationSource.FromVisual(focused) is { } focusedSource)
        {
            handled = RaiseKey(focused, focusedSource, virtualKey, pressed);

            return;
        }

        if (pressed)
            OnPreviewKeyDown(new PreviewEditorKeyEventArgs((EditorKey)virtualKey | ModifierKeys));

        var nativeArgs = new EditorKeyEventArgs((EditorKey)virtualKey | ModifierKeys);
        if (pressed)
            OnKeyDown(nativeArgs);
        else
            OnKeyUp(nativeArgs);

        if (!nativeArgs.Handled && !isRouted && PresentationSource.FromVisual(this) is { } source)
            handled = RaiseKey(this, source, virtualKey, pressed);
        else
            handled = nativeArgs.Handled;
    }

    // Raises the WPF key events of a native key message on an element: the preview event, then the event itself when the preview left it unhandled.
    private static bool RaiseKey(UIElement target, PresentationSource source, int virtualKey, bool pressed)
    {
        var args = new KeyEventArgs(Keyboard.PrimaryDevice, source, Environment.TickCount, KeyInterop.KeyFromVirtualKey(virtualKey))
        {
            RoutedEvent = pressed ? Keyboard.PreviewKeyDownEvent : Keyboard.PreviewKeyUpEvent
        };

        target.RaiseEvent(args);

        if (!args.Handled)
        {
            args.RoutedEvent = pressed ? Keyboard.KeyDownEvent : Keyboard.KeyUpEvent;
            target.RaiseEvent(args);
        }

        return args.Handled;
    }

    private PointerEventArgs CreateMouseArgs(IntPtr wParam, IntPtr lParam,
        PointerButtons? button = null, int clicks = 1)
    {
        var buttons = PointerButtons.None;
        if (((long)wParam & 1) != 0)
            buttons |= PointerButtons.Left;
        if (((long)wParam & 2) != 0)
            buttons |= PointerButtons.Right;
        if (((long)wParam & 16) != 0)
            buttons |= PointerButtons.Middle;

        return new PointerEventArgs(button ?? (buttons & PressedButtons), clicks, (short)(long)lParam, (short)((long)lParam >> 16), 0);
    }

    private static PointerButtons ButtonForMessage(int message) => message switch
    {
        0x0201 => PointerButtons.Left,
        0x0204 => PointerButtons.Right,
        _ => PointerButtons.Middle
    };

    [StructLayout(LayoutKind.Sequential)]
    private struct NativePoint
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MouseTracking
    {
        public uint Size;
        public uint Flags;
        public IntPtr Window;
        public uint HoverTime;
    }

    [DllImport("user32.dll", EntryPoint = "PeekMessageW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool PeekMessage(out MSG message, IntPtr window, uint first, uint last, uint options);

    [DllImport("user32.dll", EntryPoint = "PostMessageW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool PostMessage(IntPtr window, uint message, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern IntPtr SetFocus(IntPtr window);

    [DllImport("user32.dll")]
    private static extern IntPtr SetCapture(IntPtr window);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool ReleaseCapture();

    [DllImport("user32.dll")]
    private static extern IntPtr SetCursor(IntPtr cursor);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool TrackMouseEvent(ref MouseTracking tracking);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool ScreenToClient(IntPtr window, ref NativePoint point);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool ValidateRect(IntPtr window, IntPtr rectangle);
}
