using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace TombLib.WPF;

/// <summary>
/// Blocks the input of the windows of the calling thread while a dialog of Windows is open, and gives it back when it is disposed.
/// </summary>
/// <remarks>
/// A dialog of Windows blocks its owner alone. With a floating panel as the owner the main window stays usable, and the other way round, so a second dialog could be opened over the first. A dialog
/// that is a WPF window needs none of this: WPF blocks every window of the thread for it. The owner is left to the dialog, which enables it before it closes; an owner that is still blocked at
/// that moment would lose the activation to another program.
/// </remarks>
internal sealed class ThreadWindowsBlock : IDisposable
{
    private const uint RootAncestor = 2;

    private readonly List<IntPtr> _blocked = [];

    /// <summary>
    /// Blocks every visible window of the thread that takes input, apart from the owner of the dialog.
    /// </summary>
    /// <param name="owner">The owner of the dialog or a child of it; zero stands for the active window.</param>
    public ThreadWindowsBlock(IntPtr owner)
    {
        IntPtr ownerRoot = GetAncestor(owner == IntPtr.Zero ? GetActiveWindow() : owner, RootAncestor);

        EnumThreadWindows(GetCurrentThreadId(), (window, _) =>
        {
            if (window != ownerRoot && IsWindowVisible(window) && IsWindowEnabled(window))
                _blocked.Add(window);

            return true;
        }, IntPtr.Zero);

        foreach (IntPtr window in _blocked)
            EnableWindow(window, false);
    }

    /// <summary>
    /// Gives the input back to the windows that were blocked. A window that has closed in the meantime is ignored.
    /// </summary>
    public void Dispose()
    {
        foreach (IntPtr window in _blocked)
            EnableWindow(window, true);

        _blocked.Clear();
    }

    private delegate bool ThreadWindowCallback(IntPtr window, IntPtr parameter);

    [DllImport("kernel32.dll")]
    private static extern uint GetCurrentThreadId();

    [DllImport("user32.dll")]
    private static extern IntPtr GetActiveWindow();

    [DllImport("user32.dll")]
    private static extern IntPtr GetAncestor(IntPtr window, uint flags);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool EnumThreadWindows(uint threadId, ThreadWindowCallback callback, IntPtr parameter);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsWindowVisible(IntPtr window);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsWindowEnabled(IntPtr window);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool EnableWindow(IntPtr window, [MarshalAs(UnmanagedType.Bool)] bool enable);
}
