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
    public static WindowInteropHelper SetOwner(this Window window, IWindowOwner owner)
    {
        var helper = new WindowInteropHelper(window) { Owner = owner.Handle };

        // A native owner alone is ignored by WindowStartupLocation.CenterOwner, so link the WPF owner when there is one.
        if (WPFUtils.GetOwnerWindow(owner.Handle) is { IsVisible: true } ownerWindow && !ReferenceEquals(ownerWindow, window) && new WindowInteropHelper(ownerWindow).Handle == owner.Handle)
            window.Owner = ownerWindow;

        return helper;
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
