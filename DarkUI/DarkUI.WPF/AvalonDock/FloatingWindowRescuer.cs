using AvalonDock;
using AvalonDock.Controls;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;

namespace DarkUI.WPF.AvalonDock;

/// <summary>
/// Moves floating dock windows that ended up outside every monitor (a saved layout from another monitor
/// arrangement, a monitor that was unplugged) back onto the nearest one.
/// </summary>
public static class FloatingWindowRescuer
{
    private const uint SwpNoZOrder = 0x0004;
    private const uint SwpNoActivate = 0x0010;

    /// <summary>
    /// Watches every floating window the manager has and gets, restored from a layout or dragged out. Call it
    /// once per <see cref="DockingManager"/>.
    /// </summary>
    public static void Attach(DockingManager manager)
    {
        ArgumentNullException.ThrowIfNull(manager);

        DockFloatingWindows.Observe(manager, Watch);
    }

    /// <summary>Rescues every floating window the manager currently has (a pane that was just shown, a layout that was just loaded).</summary>
    public static void RescueAll(DockingManager manager)
    {
        ArgumentNullException.ThrowIfNull(manager);

        foreach (LayoutFloatingWindowControl window in manager.FloatingWindows.ToList())
            Rescue(window);
    }

    /// <summary>
    /// Moves the window onto the nearest monitor when its caption is not reachable. Needs a window handle,
    /// so a window that has not been shown yet is left alone.
    /// </summary>
    /// <returns><see langword="true"/> when the window was moved.</returns>
    public static bool Rescue(Window window)
    {
        ArgumentNullException.ThrowIfNull(window);

        nint handle = new WindowInteropHelper(window).Handle;

        if (handle == 0 || window.WindowState != WindowState.Normal || !GetWindowRect(handle, out NativeRect rect))
            return false;

        var current = new Rect(rect.Left, rect.Top, rect.Right - rect.Left, rect.Bottom - rect.Top);
        Rect target = FloatingWindowPlacement.Rescue(current, GetWorkAreas());

        if (target == current)
            return false;

        return SetWindowPos(handle, 0, (int)Math.Round(target.Left), (int)Math.Round(target.Top),
            (int)Math.Round(target.Width), (int)Math.Round(target.Height), SwpNoZOrder | SwpNoActivate);
    }

    private static void Watch(Window window)
    {
        window.SourceInitialized += (_, _) => Rescue(window);
        window.Loaded += (_, _) => Rescue(window);

        Rescue(window);

        // AvalonDock applies the position of the model while it brings the window up; check once more when it is done.
        window.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() => Rescue(window)));
    }

    private static List<Rect> GetWorkAreas()
    {
        var areas = new List<Rect>();

        EnumDisplayMonitors(0, 0, (nint monitor, nint deviceContext, ref NativeRect clip, nint data) =>
        {
            var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };

            if (GetMonitorInfo(monitor, ref info))
            {
                NativeRect work = info.Work;
                areas.Add(new Rect(work.Left, work.Top, work.Right - work.Left, work.Bottom - work.Top));
            }

            return true;
        }, 0);

        return areas;
    }

    private delegate bool MonitorEnumProc(nint monitor, nint deviceContext, ref NativeRect clip, nint data);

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
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetWindowRect(nint window, out NativeRect rect);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWindowPos(nint window, nint insertAfter, int x, int y, int width, int height, uint flags);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool EnumDisplayMonitors(nint deviceContext, nint clip, MonitorEnumProc callback, nint data);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetMonitorInfo(nint monitor, ref MonitorInfo info);
}
