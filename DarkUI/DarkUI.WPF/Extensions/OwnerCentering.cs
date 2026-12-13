using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;

namespace DarkUI.WPF.Extensions;

/// <summary>
/// Centers a window that opens over its owner (<see cref="WindowStartupLocation.CenterOwner"/>) once the window has its final size and frame (round 6, F102).
/// </summary>
/// <remarks>
/// <para>
/// <see cref="WindowStartupLocation.CenterOwner"/> centers a window with the size it has when it is shown. A window that sizes to its content gets its final size after the template
/// adds the frame and the content is laid out, and the window system moves a window to the position that it computes for the monitor it opens on. A native owner (the WinForms form
/// that hosts the WPF views of TombIDE) is not a WPF window, so WPF does not center on it at all, and a maximized owner reports the rectangle that it restores to. So the window ends
/// up a few pixels or tens of pixels away from the center of its owner.
/// </para>
/// <para>
/// The window style calls <see cref="Begin"/> when the template loads. The window is then centered again in the pixels of the virtual desktop, from the real frame of the owner (its
/// visible frame without the invisible resize borders; the work area of its monitor when it is maximized) and the real frame of the window, which does not depend on any scale. The window
/// stays centered while its size changes during the load, and the work ends when the dispatcher goes idle after the first layout, so a window that the user moves or that grows later is
/// left where it is.
/// </para>
/// </remarks>
internal static class OwnerCentering
{
    private const int MaximumPasses = 3;
    private const int Tolerance = 1;

    private static readonly DependencyProperty s_trackerProperty = DependencyProperty.RegisterAttached(
        "Tracker", typeof(Tracker), typeof(OwnerCentering));

    /// <summary>A frame on the virtual desktop, in pixels.</summary>
    /// <param name="Left">The left edge.</param>
    /// <param name="Top">The top edge.</param>
    /// <param name="Right">The right edge, which is not part of the frame.</param>
    /// <param name="Bottom">The bottom edge, which is not part of the frame.</param>
    internal readonly record struct Frame(int Left, int Top, int Right, int Bottom)
    {
        public int Width => Right - Left;

        public int Height => Bottom - Top;
    }

    /// <summary>The window system as the centering sees it, so that the passes can run against a stand-in.</summary>
    internal interface IPlacement
    {
        /// <summary>Gets the frame of the owner and the work area of its monitor, or <see langword="false"/> when there is no owner to center over.</summary>
        bool TryGetOwner(out Frame owner, out Frame workArea);

        /// <summary>Gets the frame of the window that is centered; <see langword="false"/> when it cannot be moved now.</summary>
        bool TryGetWindow(out Frame window);

        /// <summary>Moves the window without changing its size or its place in the z-order, and without activating it.</summary>
        void MoveBy(int dx, int dy);
    }

    /// <summary>Returns whether a window is centered over its owner by the style: it opens over an owner and is not placed by another rule.</summary>
    /// <param name="window">The window.</param>
    public static bool AppliesTo(Window window)
        => window.WindowStartupLocation == WindowStartupLocation.CenterOwner && GetOwnerHandle(window) != 0;

    /// <summary>Returns whether the style can center a window now: <see cref="AppliesTo"/> holds and the owner is on screen (neither hidden nor minimized).</summary>
    /// <param name="window">The window.</param>
    /// <remarks>
    /// A window over an owner that is hidden or minimized is not centered by the style, so it keeps the place that the window system gave it, which counts the size that the window
    /// had before the template pinned it to its content.
    /// </remarks>
    public static bool CanCenter(Window window)
        => AppliesTo(window) && Win32Placement.IsOnScreen(GetOwnerHandle(window));

    /// <summary>Starts centering a window that opens over its owner, and does nothing for any other window.</summary>
    /// <param name="window">The window, whose template has loaded.</param>
    public static void Begin(Window window)
    {
        if (window.GetValue(s_trackerProperty) is not null || !AppliesTo(window))
            return;

        var tracker = new Tracker(window);

        window.SetValue(s_trackerProperty, tracker);
        tracker.Start();
    }

    /// <summary>Plans how far a window moves to be centered over its owner.</summary>
    /// <param name="owner">The visible frame of the owner.</param>
    /// <param name="window">The visible frame of the window.</param>
    /// <param name="workArea">The work area of the monitor of the owner, which the window stays inside.</param>
    /// <returns>The horizontal and vertical move, in pixels.</returns>
    /// <remarks>A window larger than the work area starts at its top-left corner, so its title bar can be reached.</remarks>
    internal static (int Dx, int Dy) PlanShift(Frame owner, Frame window, Frame workArea)
    {
        int left = Math.Clamp(owner.Left + ((owner.Width - window.Width) / 2), workArea.Left, Math.Max(workArea.Left, workArea.Right - window.Width));
        int top = Math.Clamp(owner.Top + ((owner.Height - window.Height) / 2), workArea.Top, Math.Max(workArea.Top, workArea.Bottom - window.Height));

        return (left - window.Left, top - window.Top);
    }

    /// <summary>Centers a window over its owner, again when moving it changed its size (a move to a monitor of another scale does that).</summary>
    /// <param name="placement">The window and its owner.</param>
    /// <returns><see langword="true"/> when the window is centered, <see langword="false"/> when it has no owner to center over or cannot be moved.</returns>
    internal static bool Center(IPlacement placement)
    {
        for (int pass = 0; pass < MaximumPasses; pass++)
        {
            if (!placement.TryGetOwner(out Frame owner, out Frame workArea) || !placement.TryGetWindow(out Frame window))
                return false;

            (int dx, int dy) = PlanShift(owner, window, workArea);

            if (Math.Abs(dx) <= Tolerance && Math.Abs(dy) <= Tolerance)
                return true;

            placement.MoveBy(dx, dy);
        }

        return true;
    }

    private static nint GetOwnerHandle(Window window)
        => window.Owner is { } wpfOwner ? new WindowInteropHelper(wpfOwner).Handle : new WindowInteropHelper(window).Owner;

    private sealed class Tracker
    {
        private readonly Window _window;

        private bool _isDone;

        public Tracker(Window window)
            => _window = window;

        public void Start()
        {
            _window.SizeChanged += HandleSizeChanged;

            // The pin of the template runs at the Loaded priority, ahead of this; the idle pass sees the size that the layout of that pin gave.
            _ = _window.Dispatcher.BeginInvoke(DispatcherPriority.Loaded, CenterNow);
            _ = _window.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, Finish);
        }

        private void HandleSizeChanged(object sender, SizeChangedEventArgs e)
            => CenterNow();

        private void Finish()
        {
            CenterNow();

            _isDone = true;
            _window.SizeChanged -= HandleSizeChanged;
        }

        private void CenterNow()
        {
            if (_isDone || !_window.IsVisible || _window.WindowState != WindowState.Normal || !AppliesTo(_window))
                return;

            nint window = new WindowInteropHelper(_window).Handle;

            if (window == 0)
                return;

            using var scope = new PhysicalPixels();

            _ = Center(new Win32Placement(window, GetOwnerHandle(_window)));
        }
    }

    // The window system reads and writes pixels in the awareness of the calling thread. The pixels of the virtual desktop are the same for every window in this scope, whatever the awareness of the
    // process: the owner frame, the window frame and the move all agree.
    private readonly struct PhysicalPixels : IDisposable
    {
        private const nint PerMonitorAwareV2 = -4;

        private readonly nint _previous;

        public PhysicalPixels()
        {
            try
            {
                _previous = SetThreadDpiAwarenessContext(PerMonitorAwareV2);
            }
            catch (Exception ex) when (ex is EntryPointNotFoundException or DllNotFoundException)
            {
                _previous = 0;
            }
        }

        public void Dispose()
        {
            if (_previous != 0)
                _ = SetThreadDpiAwarenessContext(_previous);
        }

        [DllImport("user32.dll")]
        private static extern nint SetThreadDpiAwarenessContext(nint context);
    }

    private sealed class Win32Placement : IPlacement
    {
        private const int MonitorDefaultToNearest = 2;
        private const int ExtendedFrameBounds = 9;
        private const uint NoSize = 0x0001;
        private const uint NoZOrder = 0x0004;
        private const uint NoActivate = 0x0010;

        private readonly nint _window;
        private readonly nint _owner;

        public Win32Placement(nint window, nint owner)
        {
            _window = window;
            _owner = owner;
        }

        public static bool IsOnScreen(nint window)
            => IsWindowVisible(window) && !IsIconic(window);

        public bool TryGetOwner(out Frame owner, out Frame workArea)
        {
            owner = default;
            workArea = default;

            if (!IsOnScreen(_owner))
                return false;

            var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };

            if (!GetMonitorInfo(MonitorFromWindow(_owner, MonitorDefaultToNearest), ref info))
                return false;

            workArea = info.Work.ToFrame();

            // A maximized window fills the work area; the rectangle that the system reports for it reaches past the screen by the width of the resize border.
            if (IsZoomed(_owner))
            {
                owner = workArea;

                return true;
            }

            return TryGetVisibleFrame(_owner, out owner);
        }

        public bool TryGetWindow(out Frame window)
        {
            window = default;

            return IsWindowVisible(_window) && !IsIconic(_window) && !IsZoomed(_window) && TryGetVisibleFrame(_window, out window);
        }

        public void MoveBy(int dx, int dy)
        {
            if (!GetWindowRect(_window, out NativeRect rect))
                return;

            _ = SetWindowPos(_window, 0, rect.Left + dx, rect.Top + dy, 0, 0, NoSize | NoZOrder | NoActivate);
        }

        // The frame the user sees: the rectangle of the window without the invisible resize borders that a standard frame has, where the system reports them.
        private static bool TryGetVisibleFrame(nint window, out Frame frame)
        {
            if (DwmGetWindowAttribute(window, ExtendedFrameBounds, out NativeRect visible, Marshal.SizeOf<NativeRect>()) == 0 && visible.Right > visible.Left)
            {
                frame = visible.ToFrame();

                return true;
            }

            bool found = GetWindowRect(window, out NativeRect rect);

            frame = rect.ToFrame();

            return found;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct NativeRect
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;

            public readonly Frame ToFrame()
                => new(Left, Top, Right, Bottom);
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
        private static extern bool IsWindowVisible(nint window);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool IsIconic(nint window);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool IsZoomed(nint window);

        [DllImport("user32.dll")]
        private static extern nint MonitorFromWindow(nint window, int flags);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetMonitorInfo(nint monitor, ref MonitorInfo info);

        [DllImport("dwmapi.dll")]
        private static extern int DwmGetWindowAttribute(nint window, int attribute, out NativeRect value, int size);
    }
}
