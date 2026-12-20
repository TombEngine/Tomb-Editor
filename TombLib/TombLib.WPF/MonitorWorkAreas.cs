using Nickelony.Toolkit.Windowing;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace TombLib.WPF;

/// <summary>
/// Reads the work area (without the taskbar) of every monitor, in the pixels of the virtual desktop that the windowing extensions of
/// Nickelony.Toolkit.Windowing.Wpf read and write in a per-monitor DPI aware process.
/// </summary>
internal static class MonitorWorkAreas
{
    private delegate bool MonitorEnumProc(nint monitor, nint deviceContext, nint clip, nint data);

    /// <summary>Reads the work areas.</summary>
    /// <returns>The work areas; empty when the window system reports no monitor.</returns>
    public static IReadOnlyList<WindowBounds> Read()
    {
        var areas = new List<WindowBounds>();

        _ = EnumDisplayMonitors(0, 0, (monitor, _, _, _) =>
        {
            var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };

            if (GetMonitorInfo(monitor, ref info))
                areas.Add(new WindowBounds(info.Work.Left, info.Work.Top, info.Work.Right - info.Work.Left, info.Work.Bottom - info.Work.Top));

            return true;
        }, 0);

        return areas;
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
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool EnumDisplayMonitors(nint deviceContext, nint clip, MonitorEnumProc callback, nint data);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetMonitorInfo(nint monitor, ref MonitorInfo info);
}
