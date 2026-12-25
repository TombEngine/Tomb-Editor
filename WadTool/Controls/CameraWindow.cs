#nullable enable

using DrawingPoint = System.Drawing.Point;
using Nickelony.Toolkit.Windowing;
using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using TombLib.Input;
using TombLib.WPF.Controls.Rendering;

namespace WadTool.Controls;

/// <summary>
/// An unseen window that lies over a 3D view while a modal dialog is open, and gives the camera of the view what the mouse does there. The dialog blocks the window of the view as every modal dialog
/// does, so nothing but the camera can be reached. This window never becomes active: the dialog keeps the keyboard, and with it a number that is still being typed.
/// </summary>
internal sealed class CameraWindow : Window
{
    private readonly PanelItemPreview _panel;
    private readonly Func<WindowBounds?> _getBounds;
    private readonly Window _dialog;
    private readonly Window _main;

    private DrawingPoint _last;

    /// <summary>Initializes a new instance of the <see cref="CameraWindow"/> class.</summary>
    /// <param name="panel">The 3D view.</param>
    /// <param name="getBounds">Gets where the 3D view is, in pixels of the virtual desktop.</param>
    /// <param name="main">The window of the 3D view.</param>
    /// <param name="dialog">The dialog, which stays in front.</param>
    public CameraWindow(PanelItemPreview panel, Func<WindowBounds?> getBounds, Window main, Window dialog)
    {
        _panel = panel;
        _getBounds = getBounds;
        _main = main;
        _dialog = dialog;

        // Windows gives no clicks to pixels that are fully transparent.
        AllowsTransparency = true;
        Background = new SolidColorBrush(Color.FromArgb(1, 0, 0, 0));
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        ShowActivated = false;
        Focusable = false;
        Owner = main;
        Width = Height = 1.0;

        main.LocationChanged += FollowView;
        panel.SizeChanged += FollowView;
    }

    /// <summary>Shows the window over the view and behind the dialog.</summary>
    public void Cover()
    {
        Show();

        // Windows puts a window that it shows in front of the others.
        CoverView();
    }

    /// <inheritdoc/>
    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        HwndSource.FromHwnd(new WindowInteropHelper(this).Handle)?.AddHook(HandleMessage);
        CoverView();
    }

    /// <inheritdoc/>
    protected override void OnDpiChanged(DpiScale oldDpi, DpiScale newDpi)
    {
        base.OnDpiChanged(oldDpi, newDpi);
        CoverView();
    }

    /// <inheritdoc/>
    protected override void OnClosed(EventArgs e)
    {
        _main.LocationChanged -= FollowView;
        _panel.SizeChanged -= FollowView;

        base.OnClosed(e);
    }

    private void FollowView(object? sender, EventArgs e)
        => CoverView();

    // Behind the dialog, which can lie over the view where the screen is small.
    private void CoverView()
    {
        nint handle = new WindowInteropHelper(this).Handle;

        if (handle != 0 && _main.WindowState != WindowState.Minimized && _getBounds() is { } view)
            _ = SetWindowPos(handle, new WindowInteropHelper(_dialog).Handle, view.X, view.Y, view.Width, view.Height, WindowPosition.NoActivate | WindowPosition.NoOwnerZOrder);
    }

    private nint HandleMessage(nint window, int message, nint wParam, nint lParam, ref bool handled)
    {
        const int DoNotActivate = 3;

        switch ((WindowMessage)message)
        {
            case WindowMessage.MouseActivate:
                // A click from another program brings the dialog forward, as a click on the blocked window does.
                if (!_dialog.IsActive)
                    _ = _dialog.Activate();

                handled = true;

                return DoNotActivate;

            case WindowMessage.RightButtonDown or WindowMessage.RightButtonDoubleClick or WindowMessage.MiddleButtonDown or WindowMessage.MiddleButtonDoubleClick:
                _last = GetPoint(lParam);
                _ = SetCapture(window);
                handled = true;

                break;

            case WindowMessage.MouseMove:
                if (GetHeldButton(wParam) is { } button && GetCapture() == window)
                    MoveCamera(GetPoint(lParam), button);

                handled = true;

                break;

            case WindowMessage.RightButtonUp or WindowMessage.MiddleButtonUp:
                // The other button can go on with the drag.
                if (GetHeldButton(wParam) is null)
                    _ = ReleaseCapture();

                handled = true;

                break;

            case WindowMessage.MouseWheel:
                _panel.ZoomCamera((short)(wParam >> 16));
                handled = true;

                break;
        }

        return 0;
    }

    private void MoveCamera(DrawingPoint point, PointerButtons button)
    {
        _panel.NavigateCamera(_panel.Delta(point, _last), button);
        _last = point;
    }

    private static PointerButtons? GetHeldButton(nint state)
        => (state & 0x02) != 0 ? PointerButtons.Right
            : (state & 0x10) != 0 ? PointerButtons.Middle
            : null;

    private static DrawingPoint GetPoint(nint point)
        => new((short)point, (short)(point >> 16));

    private enum WindowMessage
    {
        MouseActivate = 0x0021,
        MouseMove = 0x0200,
        RightButtonDown = 0x0204,
        RightButtonUp = 0x0205,
        RightButtonDoubleClick = 0x0206,
        MiddleButtonDown = 0x0207,
        MiddleButtonUp = 0x0208,
        MiddleButtonDoubleClick = 0x0209,
        MouseWheel = 0x020A
    }

    [Flags]
    private enum WindowPosition : uint
    {
        NoActivate = 0x0010,
        NoOwnerZOrder = 0x0200
    }

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWindowPos(nint window, nint insertAfter, int x, int y, int width, int height, WindowPosition flags);

    [DllImport("user32.dll")]
    private static extern nint SetCapture(nint window);

    [DllImport("user32.dll")]
    private static extern nint GetCapture();

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool ReleaseCapture();
}
