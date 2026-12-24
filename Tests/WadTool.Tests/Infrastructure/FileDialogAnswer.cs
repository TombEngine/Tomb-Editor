using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Threading;

namespace WadTool.Tests.Infrastructure;

/// <summary>Answers the next file dialog of the system that opens on the UI thread of the tests, as a user who types the path of a file and clicks the button of the dialog.</summary>
internal sealed class FileDialogAnswer : IDisposable
{
    private const uint SetText = 0x000C;
    private const uint Command = 0x0111;
    private const int Ok = 1;
    private const int Cancel = 2;

    private readonly DispatcherTimer _timer = new(DispatcherPriority.Input) { Interval = TimeSpan.FromMilliseconds(50) };

    // A dialog takes the main window as its owner while no window is active, and the owner has to be shown. The one of the test application can be a window that another test only made.
    private readonly Window _owner = new() { Width = 100.0, Height = 100.0, Left = -10000.0, Top = -10000.0, ShowActivated = false, ShowInTaskbar = false };
    private readonly Window? _previousMainWindow = Application.Current.MainWindow;

    /// <summary>Waits for a file dialog and answers it.</summary>
    /// <param name="path">The path, or <see langword="null"/> to cancel the dialog.</param>
    public FileDialogAnswer(string? path)
    {
        _owner.Show();
        Application.Current.MainWindow = _owner;

        _timer.Tick += (_, _) => Answer(path);
        _timer.Start();
    }

    /// <summary>Gets a value indicating whether a dialog was answered.</summary>
    public bool WasAsked { get; private set; }

    /// <inheritdoc/>
    public void Dispose()
    {
        _timer.Stop();
        Application.Current.MainWindow = _previousMainWindow;
        _owner.Close();
    }

    private void Answer(string? path)
    {
        IntPtr dialog = FindDialog();

        if (dialog == IntPtr.Zero)
            return;

        if (path is not null)
        {
            IntPtr name = FindDescendant(dialog, "Edit");

            if (name == IntPtr.Zero)
                return;

            _ = SendMessage(name, SetText, IntPtr.Zero, path);
        }

        _timer.Stop();
        WasAsked = true;
        _ = PostMessage(dialog, Command, path is null ? Cancel : Ok, IntPtr.Zero);
    }

    private static IntPtr FindDialog()
    {
        IntPtr found = IntPtr.Zero;

        _ = EnumThreadWindows(GetCurrentThreadId(), (window, _) =>
        {
            if (!IsWindowVisible(window) || GetClass(window) != "#32770")
                return true;

            found = window;
            return false;
        }, IntPtr.Zero);

        return found;
    }

    private static IntPtr FindDescendant(IntPtr parent, string className)
    {
        IntPtr found = IntPtr.Zero;

        _ = EnumChildWindows(parent, (window, _) =>
        {
            if (!IsWindowVisible(window) || GetClass(window) != className)
                return true;

            found = window;
            return false;
        }, IntPtr.Zero);

        return found;
    }

    private static string GetClass(IntPtr window)
    {
        char[] name = new char[64];

        return new string(name, 0, GetClassName(window, name, name.Length));
    }

    private delegate bool WindowCallback(IntPtr window, IntPtr parameter);

    [DllImport("user32.dll")]
    private static extern bool EnumThreadWindows(uint thread, WindowCallback callback, IntPtr parameter);

    [DllImport("user32.dll")]
    private static extern bool EnumChildWindows(IntPtr parent, WindowCallback callback, IntPtr parameter);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetClassName(IntPtr window, [Out] char[] name, int count);

    [DllImport("user32.dll")]
    private static extern bool IsWindowVisible(IntPtr window);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr SendMessage(IntPtr window, uint message, IntPtr parameter, string text);

    [DllImport("user32.dll")]
    private static extern bool PostMessage(IntPtr window, uint message, nint parameter, IntPtr value);

    [DllImport("kernel32.dll")]
    private static extern uint GetCurrentThreadId();
}
