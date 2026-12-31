#nullable enable

using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;

namespace DarkUI.WPF.Extensions;

/// <summary>
/// Puts the window of an open popup into the layer of the window that it belongs to. WPF keeps the window of a popup on top of the windows of every program and gives it an owner only while the
/// program is in front, which fits a menu and not a popup that stays open: that one has to go behind other windows together with its window.
/// </summary>
internal static class PopupLayering
{
    private const int OwnerIndex = -8;
    private const uint PreviousWindow = 3;

    // Keeps the size, the place and the activation, leaves the owner where it is and tells the window nothing it could answer.
    private const uint OrderOnly = 0x0001 | 0x0002 | 0x0010 | 0x0200 | 0x0400;

    private static readonly IntPtr s_notTopmost = new(-2);

    /// <summary>Makes a window the owner of an open popup and puts the popup right above it, below the other windows that are in front of the owner.</summary>
    /// <param name="popup">The popup, whose window exists.</param>
    /// <param name="owner">The window that the popup belongs to.</param>
    public static void PlaceAbove(Popup popup, Window owner)
    {
        IntPtr ownerHandle = new WindowInteropHelper(owner).Handle;

        if (ownerHandle == IntPtr.Zero || popup.Child is not { } child || PresentationSource.FromVisual(child) is not HwndSource { Handle: var handle })
            return;

        // Without an owner first: Wine keeps a window that is right above its owner where it is, and with that on top of all windows.
        _ = SetWindowLongPtr(handle, OwnerIndex, IntPtr.Zero);
        _ = SetWindowPos(handle, s_notTopmost, 0, 0, 0, 0, OrderOnly);
        _ = SetWindowLongPtr(handle, OwnerIndex, ownerHandle);

        IntPtr above = GetWindow(ownerHandle, PreviousWindow);

        // No window above the owner stands for the top of the order, which is the value of no window as well.
        if (above != handle)
            _ = SetWindowPos(handle, above, 0, 0, 0, 0, OrderOnly);
    }

    /// <summary>Gets a value that tells whether a window takes input: a dialog or a message box of the system disables its owner, but not the popups of the owner.</summary>
    /// <param name="window">The window.</param>
    public static bool TakesInput(Window window)
        => new WindowInteropHelper(window).Handle is var handle && handle != IntPtr.Zero && IsWindowEnabled(handle);

    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")]
    private static extern IntPtr SetWindowLongPtr(IntPtr window, int index, IntPtr value);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWindowPos(IntPtr window, IntPtr insertAfter, int x, int y, int width, int height, uint flags);

    [DllImport("user32.dll")]
    private static extern IntPtr GetWindow(IntPtr window, uint command);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsWindowEnabled(IntPtr window);
}
