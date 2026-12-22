using System;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using WindowChrome = Microsoft.Windows.Shell.WindowChrome;

namespace DarkUI.WPF.AvalonDock;

/// <summary>
/// Makes the caption, the caption buttons and the resize borders of a floating dock window answer the pointer where they are drawn, on a monitor of any scale.
/// </summary>
/// <remarks>
/// The window chrome of AvalonDock converts the pointer with the scale of the system, which it reads once. On a monitor of another scale it looks for the button under the pointer in
/// the wrong place, finds none and takes the press for a press on the caption. The style of the floating windows switches this property on, so every host of the theme has it.
/// </remarks>
public static class FloatingWindowChrome
{
    private const int WmNcHitTest = 0x0084;

    private static readonly HwndSourceHook s_hook = HandleMessage;

    private static readonly DependencyPropertyDescriptor s_chrome = DependencyPropertyDescriptor.FromProperty(WindowChrome.WindowChromeProperty, typeof(Window));

    /// <summary>Whether the window finds the part under the pointer with the scale of the monitor it is on.</summary>
    public static readonly DependencyProperty FollowsMonitorScaleProperty = DependencyProperty.RegisterAttached(
        "FollowsMonitorScale", typeof(bool), typeof(FloatingWindowChrome), new PropertyMetadata(false, OnFollowsMonitorScaleChanged));

    /// <summary>Gets whether the window finds the part under the pointer with the scale of the monitor it is on.</summary>
    public static bool GetFollowsMonitorScale(Window window)
        => (bool)window.GetValue(FollowsMonitorScaleProperty);

    /// <summary>Sets whether the window finds the part under the pointer with the scale of the monitor it is on.</summary>
    public static void SetFollowsMonitorScale(Window window, bool value)
        => window.SetValue(FollowsMonitorScaleProperty, value);

    private static void OnFollowsMonitorScaleChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not Window window)
            return;

        window.SourceInitialized -= HandleSourceInitialized;
        window.Closed -= HandleClosed;
        s_chrome.RemoveValueChanged(window, HandleChromeChanged);
        RemoveHook(window);

        if (e.NewValue is not true)
            return;

        window.SourceInitialized += HandleSourceInitialized;
        window.Closed += HandleClosed;
        s_chrome.AddValueChanged(window, HandleChromeChanged);
        AddHook(window);
    }

    // The chrome adds its hook here or, when the window has its handle already, at the time the chrome is set. A window can be loaded before this event, so Loaded is too early.
    private static void HandleSourceInitialized(object? sender, EventArgs e)
    {
        if (sender is Window window)
            MoveHookToTheFront(window);
    }

    private static void HandleChromeChanged(object? sender, EventArgs e)
    {
        if (sender is not Window window)
            return;

        // The chrome waits for the same event from now on, so this handler goes behind that of the chrome.
        window.SourceInitialized -= HandleSourceInitialized;
        window.SourceInitialized += HandleSourceInitialized;
        MoveHookToTheFront(window);
    }

    // The descriptor holds the window until its handler is removed.
    private static void HandleClosed(object? sender, EventArgs e)
    {
        if (sender is Window window)
            s_chrome.RemoveValueChanged(window, HandleChromeChanged);
    }

    // The hook that was added last gets a message first, and the hook of the chrome lets no hit test pass.
    private static void MoveHookToTheFront(Window window)
    {
        RemoveHook(window);
        AddHook(window);
    }

    private static void AddHook(Window window)
        => (PresentationSource.FromVisual(window) as HwndSource)?.AddHook(s_hook);

    private static void RemoveHook(Window window)
        => (PresentationSource.FromVisual(window) as HwndSource)?.RemoveHook(s_hook);

    private static nint HandleMessage(nint handle, int message, nint wParam, nint lParam, ref bool handled)
    {
        if (message != WmNcHitTest)
            return 0;

        if (HwndSource.FromHwnd(handle) is not { RootVisual: Window window, CompositionTarget: { } target } || WindowChrome.GetWindowChrome(window) is not { } chrome)
            return 0;

        if (!GetWindowRect(handle, out NativeRect bounds))
            return 0;

        // The two halves are signed: a monitor to the left of the primary one, or above it, has negative coordinates.
        int x = (short)(lParam & 0xFFFF) - bounds.Left;
        int y = (short)((lParam >> 16) & 0xFFFF) - bounds.Top;

        Thickness border = chrome.ResizeBorderThickness;
        var layout = new WindowChromeLayout(chrome.CaptionHeight, border.Left, border.Top, border.Right, border.Bottom);
        WindowChromeArea area = layout.HitTest(x, y, bounds.Right - bounds.Left, bounds.Bottom - bounds.Top, target.TransformToDevice.M11);

        if (area != WindowChromeArea.Client && IsControl(window, target.TransformFromDevice.Transform(new Point(x, y))))
            area = WindowChromeArea.Client;

        handled = true;

        return (nint)area;
    }

    private static bool IsControl(Window window, Point point)
        => window.InputHitTest(point) is { } element && WindowChrome.GetIsHitTestVisibleInChrome(element);

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeRect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetWindowRect(nint window, out NativeRect rect);
}
