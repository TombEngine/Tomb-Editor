using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Threading;
using System.Windows.Threading;

namespace TestSupport;

/// <summary>
/// Measures where windows are on the screen, in the physical pixels of the virtual desktop whatever the awareness of the test process, and lets the layout and the queued dispatcher work
/// of a shown window settle.
/// </summary>
internal static class WindowPlacementKit
{
    private const nint PerMonitorAwareV2 = -4;
    private const uint MonitorDefaultToNearest = 2;
    private const int ExtendedFrameBounds = 9;

    /// <summary>Gets the rectangle of a window as the system reports it.</summary>
    public static NativeRect GetRect(Window window)
    {
        using var scope = ThreadAwareness.Physical();

        if (!GetWindowRect(new WindowInteropHelper(window).Handle, out NativeRect rect))
            throw new InvalidOperationException("The system did not report the rectangle of the window.");

        return rect;
    }

    /// <summary>
    /// Gets the rectangle of a window in the pixels that the window itself is placed in: those of the desktop when it is aware of the display scale, otherwise the pixels at 96 dpi that the
    /// system scales it from. Its <see cref="Window.Left"/> and <see cref="Window.Top"/> times the scale that WPF gives the window are this rectangle, at any display scale.
    /// </summary>
    public static NativeRect GetRectInOwnPixels(Window window)
    {
        nint handle = new WindowInteropHelper(window).Handle;
        using var scope = new ThreadAwareness(GetWindowDpiAwarenessContext(handle));

        if (!GetWindowRect(handle, out NativeRect rect))
            throw new InvalidOperationException("The system did not report the rectangle of the window.");

        return rect;
    }

    /// <summary>
    /// Gets the frame that the user sees: the work area of the monitor for a maximized window, otherwise the frame without the invisible resize borders that the system frame has.
    /// </summary>
    public static NativeRect GetVisibleFrame(Window window)
        => GetVisibleFrame(new WindowInteropHelper(window).Handle);

    /// <summary>Gets the frame that the user sees of the window that a handle names, as <see cref="GetVisibleFrame(Window)"/> does.</summary>
    public static NativeRect GetVisibleFrame(nint handle)
    {
        using var scope = ThreadAwareness.Physical();

        if (IsZoomed(handle))
            return GetMonitorWorkArea(handle);

        if (DwmGetWindowAttribute(handle, ExtendedFrameBounds, out NativeRect frame, Marshal.SizeOf<NativeRect>()) == 0)
            return frame;

        return GetWindowRect(handle, out NativeRect rect) ? rect : throw new InvalidOperationException("The system did not report the rectangle of the window.");
    }

    /// <summary>Gets how far the center of the frame of one window is from the center of the frame of another, in pixels (horizontal and vertical).</summary>
    public static (double X, double Y) CenterOffsetOfFrames(Window window, Window other)
    {
        NativeRect frame = GetVisibleFrame(window);
        NativeRect otherFrame = GetVisibleFrame(other);

        return (frame.CenterX - otherFrame.CenterX, frame.CenterY - otherFrame.CenterY);
    }

    /// <summary>Gets how far the center of the frame of a window is from the center of the frame of the window that a handle names, in pixels (horizontal and vertical).</summary>
    public static (double X, double Y) CenterOffsetOfFrames(Window window, nint otherHandle)
    {
        NativeRect frame = GetVisibleFrame(window);
        NativeRect otherFrame = GetVisibleFrame(otherHandle);

        return (frame.CenterX - otherFrame.CenterX, frame.CenterY - otherFrame.CenterY);
    }

    /// <summary>Lists the work areas of the monitors, the primary one first.</summary>
    public static List<NativeRect> GetMonitors()
    {
        using var scope = ThreadAwareness.Physical();

        var found = new List<(NativeRect Work, bool IsPrimary)>();

        bool enumerated = EnumDisplayMonitors(0, 0, (monitor, _, _, _) =>
        {
            var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };

            if (GetMonitorInfo(monitor, ref info))
                found.Add((info.Work, (info.Flags & 1) != 0));

            return true;
        }, 0);

        if (!enumerated)
            throw new InvalidOperationException("The system did not list the monitors.");

        return [.. found.OrderByDescending(static item => item.IsPrimary).Select(static item => item.Work)];
    }

    /// <summary>Moves a shown window to a rectangle of the virtual desktop, without activating it.</summary>
    public static void MoveTo(Window window, int left, int top, int width, int height)
    {
        using var scope = ThreadAwareness.Physical();

        if (!SetWindowPos(new WindowInteropHelper(window).Handle, 0, left, top, width, height, 0x0004 | 0x0010))
            throw new InvalidOperationException("The system did not move the window.");
    }

    /// <summary>
    /// Runs the dispatcher work that a shown window queues behind its first layout (the template hooks run at the Loaded priority and the settle passes at the idle one), and waits for the
    /// messages that the window system posts in answer to a move.
    /// </summary>
    public static void Settle()
    {
        for (int pass = 0; pass < 5; pass++)
        {
            var frame = new DispatcherFrame();

            _ = Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() => frame.Continue = false));
            Dispatcher.PushFrame(frame);

            Thread.Sleep(15);
        }
    }

    private static NativeRect GetMonitorWorkArea(nint window)
    {
        var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };

        if (!GetMonitorInfo(MonitorFromWindow(window, MonitorDefaultToNearest), ref info))
            throw new InvalidOperationException("The system did not report the monitor of the window.");

        return info.Work;
    }

    [StructLayout(LayoutKind.Sequential)]
    public readonly struct NativeRect
    {
        public readonly int Left;
        public readonly int Top;
        public readonly int Right;
        public readonly int Bottom;

        public int Width => Right - Left;

        public int Height => Bottom - Top;

        public double CenterX => (Left + Right) / 2.0;

        public double CenterY => (Top + Bottom) / 2.0;

        public override string ToString()
            => $"({Left},{Top} {Width}x{Height})";
    }

    // Gives the calling thread an awareness of the display scale until it is disposed: the one of the pixels of the desktop (Physical), so the measures agree whatever the awareness of the
    // process, or the one of a window.
    private readonly struct ThreadAwareness : IDisposable
    {
        private readonly nint _previous;

        public ThreadAwareness(nint awareness)
            => _previous = SetThreadDpiAwarenessContext(awareness);

        public static ThreadAwareness Physical()
            => new(PerMonitorAwareV2);

        public void Dispose()
        {
            if (_previous != 0)
                _ = SetThreadDpiAwarenessContext(_previous);
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MonitorInfo
    {
        public int Size;
        public NativeRect Monitor;
        public NativeRect Work;
        public uint Flags;
    }

    private delegate bool MonitorEnumProc(nint monitor, nint context, nint area, nint data);

    [DllImport("user32.dll")]
    private static extern nint SetThreadDpiAwarenessContext(nint context);

    [DllImport("user32.dll")]
    private static extern nint GetWindowDpiAwarenessContext(nint window);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetWindowRect(nint window, out NativeRect rect);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsZoomed(nint window);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool EnumDisplayMonitors(nint context, nint clip, MonitorEnumProc callback, nint data);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWindowPos(nint window, nint insertAfter, int x, int y, int width, int height, uint flags);

    [DllImport("user32.dll")]
    private static extern nint MonitorFromWindow(nint window, uint flags);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetMonitorInfo(nint monitor, ref MonitorInfo info);

    [DllImport("dwmapi.dll")]
    private static extern int DwmGetWindowAttribute(nint window, int attribute, out NativeRect value, int size);
}
