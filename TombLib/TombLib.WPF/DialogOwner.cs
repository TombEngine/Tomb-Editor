#nullable enable

using System;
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
    /// Gets the handle of the native owner, or <see cref="IntPtr.Zero"/> when none is registered (an application with a WPF main window).
    /// </summary>
    public static IntPtr Handle => s_handle;

    /// <summary>
    /// Registers the native window that owns the dialogs.
    /// </summary>
    /// <param name="handle">The handle of the main form, or <see cref="IntPtr.Zero"/> to forget it.</param>
    public static void Register(IntPtr handle)
        => s_handle = handle;

    /// <summary>
    /// Makes the registered window the owner of a dialog that has no WPF owner.
    /// </summary>
    /// <param name="window">The dialog, before it is shown.</param>
    /// <returns><see langword="true"/> when the dialog got the owner.</returns>
    public static bool Attach(Window window)
    {
        ArgumentNullException.ThrowIfNull(window);

        if (window.Owner is not null || s_handle == IntPtr.Zero)
            return false;

        var helper = new WindowInteropHelper(window);

        if (helper.Owner != IntPtr.Zero)
            return false;

        helper.Owner = s_handle;
        window.ShowInTaskbar = false;

        return true;
    }
}
