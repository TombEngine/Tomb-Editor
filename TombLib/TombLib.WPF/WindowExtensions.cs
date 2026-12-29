using Nickelony.Toolkit.Windowing;
using Nickelony.Toolkit.Windowing.Wpf;
using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using TombLib.Services;

namespace TombLib.WPF;

public static class WindowExtensions
{
    private sealed class Win32WindowWrapper : IWindowOwner
    {
        public IntPtr Handle { get; }

        public Win32WindowWrapper(IntPtr handle)
        {
            Handle = handle;
        }
    }

    /// <summary>Assigns native ownership to a WPF window.</summary>
    public static void SetOwner(this Window window, IWindowOwner owner)
    {
        // The Toolkit refuses a handle of zero, which a caller that found no window passes: such a window stays as it is.
        if (owner.Handle != IntPtr.Zero)
            window.SetOwner(new NativeWindow(owner.Handle, NativeWindowKind.Win32));

        // A native owner alone is ignored by WindowStartupLocation.CenterOwner, so link the WPF owner when there is one.
        if (WPFUtils.GetOwnerWindow(owner.Handle) is { IsVisible: true } ownerWindow && !ReferenceEquals(ownerWindow, window) && new WindowInteropHelper(ownerWindow).Handle == owner.Handle)
            window.Owner = ownerWindow;
    }

    /// <summary>Closes a window, which can ask the user and stay open.</summary>
    /// <param name="window">The window.</param>
    /// <returns><see langword="true"/> when it is closed.</returns>
    public static bool TryClose(this Window window)
    {
        bool isClosed = false;

        window.Closed += OnClosed;
        window.Close();
        window.Closed -= OnClosed;

        return isClosed;

        void OnClosed(object? sender, EventArgs e) => isClosed = true;
    }

    /// <summary>Gets the native owner contract for a WPF window, creating its handle if necessary.</summary>
    public static IWindowOwner GetWin32Window(this Window window)
    {
        var helper = new WindowInteropHelper(window);

        if (helper.Handle == IntPtr.Zero)
            helper.EnsureHandle();

        return new Win32WindowWrapper(helper.Handle);
    }

    /// <summary>Validates a native window owner before invoking an editor command.</summary>
    public static bool IsValid(this IWindowOwner? owner) => owner is not null && owner.Handle != IntPtr.Zero && IsWindow(owner.Handle);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsWindow(IntPtr window);
}
