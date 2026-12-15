using Nickelony.Toolkit.Windowing;
using Nickelony.Toolkit.Windowing.Wpf;
using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace TombLib.WPF;

/// <summary>
/// The native window that owns the WPF dialogs of an application whose main window is not a WPF window.
/// </summary>
/// <remarks>
/// <para>
/// TombIDE is a WinForms application and the studio sits in an <c>ElementHost</c>, so no WPF window exists to own a dialog. A modal dialog without an owner is a
/// window of its own on the taskbar order: after the user switches to another application and back, the main window comes to the front over the dialog, and
/// the dialog, which still blocks the main window, cannot be reached. The host registers its form once, and every dialog that has no WPF owner is attached to it
/// with <see cref="Attach"/>, so the dialog stays above the form and moves with it.
/// </para>
/// <para>Call every member on the UI thread.</para>
/// </remarks>
public static class DialogOwner
{
    private static IntPtr s_handle;

    /// <summary>
    /// Gets the handle of the native owner, or <see cref="IntPtr.Zero"/> when none is registered (an application with a WPF main window) or the registered window is gone.
    /// </summary>
    public static IntPtr Handle => s_handle != IntPtr.Zero && IsWindow(s_handle) ? s_handle : IntPtr.Zero;

    /// <summary>
    /// Gets the shown WPF window that a handle names.
    /// </summary>
    /// <param name="handle">The handle of a window, such as <see cref="Handle"/>.</param>
    /// <returns>The window, or <see langword="null"/> when the handle is zero or names a window that is not a shown WPF window of the application, such as a WinForms form.</returns>
    /// <remarks>A dialog that a WPF window owns as its <see cref="Window.Owner"/> centers over it and closes with it, which an owner that is only a handle does not give.</remarks>
    public static Window? FindWindow(IntPtr handle)
        => handle != IntPtr.Zero && WPFUtils.GetOwnerWindow(handle) is { IsVisible: true } candidate && new WindowInteropHelper(candidate).Handle == handle ? candidate : null;

    /// <summary>
    /// Gets the WPF window of the registered owner.
    /// </summary>
    /// <returns>The window, or <see langword="null"/> when no owner is registered or it is not a shown WPF window (the WinForms form of TombIDE).</returns>
    public static Window? GetWindow()
        => FindWindow(Handle);

    /// <summary>
    /// Makes the native owner that a dialog or a message box is given for a handle.
    /// </summary>
    /// <param name="handle">The handle of the owner, such as <see cref="Handle"/>.</param>
    /// <returns>The owner, or <see langword="null"/> for <see cref="IntPtr.Zero"/>: a zero handle names no window, and a dialog with no native owner is owned by a WPF window of the application, as it was before.</returns>
    public static NativeWindow? NativeOwnerOf(IntPtr handle)
        => handle == IntPtr.Zero ? null : new NativeWindow(handle, NativeWindowKind.Win32);

    /// <summary>
    /// Registers the native window that owns the dialogs.
    /// </summary>
    /// <param name="handle">The handle of the main form, or <see cref="IntPtr.Zero"/> to forget it.</param>
    public static void Register(IntPtr handle)
        => s_handle = handle;

    /// <summary>
    /// Forgets the owner when it is the one that is registered, as a host does when its form goes away.
    /// </summary>
    /// <param name="handle">The handle that the host registered.</param>
    public static void Unregister(IntPtr handle)
    {
        if (s_handle == handle)
            s_handle = IntPtr.Zero;
    }

    /// <summary>
    /// Makes the registered window the owner of a dialog that has no WPF owner.
    /// </summary>
    /// <param name="window">The dialog, before it is shown.</param>
    /// <returns><see langword="true"/> when the dialog got the owner.</returns>
    public static bool Attach(Window window)
    {
        // A form whose handle is gone (closed, or being recreated) is no owner: the dialog then has none, which is better than a window that cannot be created.
        IntPtr owner = Handle;

        if (window.Owner is not null || owner == IntPtr.Zero)
            return false;

        var helper = new WindowInteropHelper(window);

        if (helper.Owner != IntPtr.Zero)
            return false;

        window.SetOwner(new NativeWindow(owner, NativeWindowKind.Win32));
        window.ShowInTaskbar = false;

        // A dialog with an owner opens over it; one that has none keeps the start location of its XAML (the center of the screen).
        if (window.WindowStartupLocation == WindowStartupLocation.CenterScreen)
            window.WindowStartupLocation = WindowStartupLocation.CenterOwner;

        return true;
    }

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsWindow(IntPtr handle);
}
