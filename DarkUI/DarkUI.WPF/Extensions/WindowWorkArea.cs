using System;
using System.Runtime.InteropServices;
using System.Windows;

namespace DarkUI.WPF.Extensions;

/// <summary>
/// Tells how large a window can be on the monitor that it opens on. <see cref="SystemParameters.WorkArea"/> knows the primary monitor only.
/// </summary>
public static class WindowWorkArea
{
    private const int MonitorDefaultToNearest = 2;
    private const double PixelsPerInch = 96.0;

    /// <summary>Gets the size of the work area (the screen without the task bar) of the monitor of a window.</summary>
    /// <param name="window">The handle of the window, such as the owner of a dialog, or 0 for the primary monitor.</param>
    /// <returns>The size, in the device-independent units that a window on that monitor has.</returns>
    public static Size GetSize(nint window)
    {
        var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
        uint dpi = window == 0 ? 0 : GetDpiForWindow(window);

        if (dpi == 0 || !GetMonitorInfo(MonitorFromWindow(window, MonitorDefaultToNearest), ref info))
            return SystemParameters.WorkArea.Size;

        double scale = PixelsPerInch / dpi;

        return new Size(Math.Max(0, info.Work.Right - info.Work.Left) * scale, Math.Max(0, info.Work.Bottom - info.Work.Top) * scale);
    }

    /// <summary>Gets the work area of the monitor of a point, or of the nearest monitor when the point is on none.</summary>
    /// <param name="point">The point, in pixels of the virtual desktop.</param>
    /// <returns>The area, in pixels of the virtual desktop, or <see langword="null"/> when the system names no monitor.</returns>
    public static Rect? GetPixelsAt(Point point)
    {
        var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
        var pixel = new NativePoint { X = (int)Math.Floor(point.X), Y = (int)Math.Floor(point.Y) };

        if (!GetMonitorInfo(MonitorFromPoint(pixel, MonitorDefaultToNearest), ref info))
            return null;

        return new Rect(info.Work.Left, info.Work.Top, Math.Max(0, info.Work.Right - info.Work.Left), Math.Max(0, info.Work.Bottom - info.Work.Top));
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativePoint
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeRect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MonitorInfo
    {
        public int Size;
        public NativeRect Monitor;
        public NativeRect Work;
        public uint Flags;
    }

    [DllImport("user32.dll")]
    private static extern uint GetDpiForWindow(nint window);

    [DllImport("user32.dll")]
    private static extern nint MonitorFromWindow(nint window, int flags);

    [DllImport("user32.dll")]
    private static extern nint MonitorFromPoint(NativePoint point, int flags);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetMonitorInfo(nint monitor, ref MonitorInfo info);
}
