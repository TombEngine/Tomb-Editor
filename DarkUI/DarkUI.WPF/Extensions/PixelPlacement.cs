using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

namespace DarkUI.WPF.Extensions;

/// <summary>
/// Places a window at a point of the screen, such as the pointer, in the pixels of the virtual desktop.
/// </summary>
/// <remarks>
/// <see cref="Window.Left"/> and <see cref="Window.Top"/> count in the units of the monitor that the window is on, which differ from one monitor to the next, and before the window is shown
/// nothing says which monitor that is: two monitors of different scales can share the same units. A pixel (<see cref="Visual.PointToScreen"/>) names one place, also left of or above the
/// primary monitor, where it is negative.
/// </remarks>
public static class PixelPlacement
{
    private const int MaximumPasses = 3;
    private const uint NoSize = 0x0001;
    private const uint NoZOrder = 0x0004;
    private const uint NoActivate = 0x0010;

    /// <summary>Lets a window open with its top-left corner at a place, kept inside the work area of the monitor of a point.</summary>
    /// <param name="window">The window, which is not shown yet.</param>
    /// <param name="position">The place, in pixels.</param>
    /// <param name="anchor">The point that the window belongs to, in pixels, such as the pointer.</param>
    public static void OpenAt(Window window, Point position, Point anchor)
    {
        window.WindowStartupLocation = WindowStartupLocation.Manual;
        window.SourceInitialized += Place;
        window.Loaded += PlaceOnce;

        void Place(object? sender, EventArgs e)
            => MoveInside(window, position, anchor);

        // The window can get the size for the scale of its monitor only when it is on the screen.
        void PlaceOnce(object sender, RoutedEventArgs e)
        {
            window.Loaded -= PlaceOnce;
            Place(sender, e);
        }
    }

    /// <summary>Moves a window that has a handle, without changing its size or its place in the z-order, and without activating it.</summary>
    /// <param name="window">The window.</param>
    /// <param name="position">The place of its top-left corner, in pixels.</param>
    public static void MoveTo(Window window, Point position)
        => Move(new WindowInteropHelper(window).Handle, position);

    /// <summary>Finds the place where a window lies inside an area. A window that is larger than the area starts at its top-left corner.</summary>
    /// <param name="window">The wanted bounds of the window.</param>
    /// <param name="area">The area.</param>
    /// <returns>The place of the top-left corner of the window.</returns>
    internal static Point Fit(Rect window, Rect area)
        => new(Math.Max(Math.Min(window.X, area.Right - window.Width), area.X), Math.Max(Math.Min(window.Y, area.Bottom - window.Height), area.Y));

    private static void MoveInside(Window window, Point position, Point anchor)
    {
        nint handle = new WindowInteropHelper(window).Handle;
        Rect? area = WindowWorkArea.GetPixelsAt(anchor);

        // A window that arrives on a monitor of another scale gets another size, so the place is computed again.
        for (int pass = 0; pass < MaximumPasses && GetWindowRect(handle, out NativeRect rect); pass++)
        {
            var wanted = new Rect(position, new Size(rect.Right - rect.Left, rect.Bottom - rect.Top));
            Point place = Fit(wanted, area ?? wanted);

            if (Math.Round(place.X) == rect.Left && Math.Round(place.Y) == rect.Top)
                return;

            Move(handle, place);
        }
    }

    private static void Move(nint handle, Point position)
        => _ = SetWindowPos(handle, 0, (int)Math.Round(position.X), (int)Math.Round(position.Y), 0, 0, NoSize | NoZOrder | NoActivate);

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

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWindowPos(nint window, nint insertAfter, int x, int y, int width, int height, uint flags);
}
