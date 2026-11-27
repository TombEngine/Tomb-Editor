using Nickelony.Toolkit.Windowing;
using Nickelony.Toolkit.Windowing.Wpf;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace TombLib.WPF.Dialogs;

/// <summary>Centers a shown dialog window over its owner or its screen, in device pixels.</summary>
/// <remarks>
/// The window of the dialog service learns its size only once it is on screen, after the start location was applied with another size, so it is
/// centered again once its size is final. The owner is measured with its real bounds, which are those of the screen for a maximized owner, and a
/// native owner such as a WinForms form counts as well as a WPF one.
/// </remarks>
internal static class DialogWindowPlacement
{
    private const uint MonitorDefaultToNearest = 2;

    /// <summary>Centers a window that has a handle, and keeps it on the screens.</summary>
    /// <param name="window">The shown window.</param>
    /// <param name="location">Where the window belongs; <see cref="WindowStartupLocation.Manual"/> leaves it where it is.</param>
    public static void Center(Window window, WindowStartupLocation location)
    {
        WindowBounds? target = location switch
        {
            WindowStartupLocation.CenterOwner => GetOwnerBounds(window),
            WindowStartupLocation.CenterScreen => GetScreenUnderCursor(),
            _ => null
        };

        if (target is null)
            return;

        _ = window.FitToScreens(window.GetBounds(), target);
    }

    /// <summary>Gets the native owner of a window that the user can see, or <c>0</c> when it has none.</summary>
    /// <param name="window">The shown window.</param>
    /// <remarks>
    /// WPF parks a window that has no owner and no taskbar button under a hidden window of its own, which is no owner of the user's and is not
    /// counted.
    /// </remarks>
    public static nint GetVisibleOwner(Window window)
    {
        nint owner = window.Owner is { } wpfOwner ? new WindowInteropHelper(wpfOwner).Handle : new WindowInteropHelper(window).Owner;

        return owner != 0 && IsWindowVisible(owner) ? owner : 0;
    }

    private static WindowBounds? GetOwnerBounds(Window window)
    {
        nint owner = GetVisibleOwner(window);

        if (owner == 0 || IsIconic(owner) || !GetWindowRect(owner, out Rect32 rect))
            return null;

        return new WindowBounds(rect.Left, rect.Top, rect.Right - rect.Left, rect.Bottom - rect.Top);
    }

    // The screen center of WPF is the one of the screen under the mouse.
    private static WindowBounds? GetScreenUnderCursor()
    {
        if (!GetCursorPos(out Point32 cursor))
            return null;

        nint monitor = MonitorFromPoint(cursor, MonitorDefaultToNearest);
        var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };

        if (monitor == 0 || !GetMonitorInfo(monitor, ref info))
            return null;

        Rect32 work = info.WorkArea;

        return new WindowBounds(work.Left, work.Top, work.Right - work.Left, work.Bottom - work.Top);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect32
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Point32
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MonitorInfo
    {
        public int Size;
        public Rect32 Monitor;
        public Rect32 WorkArea;
        public uint Flags;
    }

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetWindowRect(nint window, out Rect32 rect);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsIconic(nint window);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsWindowVisible(nint window);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetCursorPos(out Point32 point);

    [DllImport("user32.dll")]
    private static extern nint MonitorFromPoint(Point32 point, uint flags);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetMonitorInfo(nint monitor, ref MonitorInfo info);
}
