using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Threading;

namespace WadTool.Tests.Infrastructure;

/// <summary>Answers the next file dialog of the system that opens on the UI thread of the tests, as a user who types the path of a file, or keeps the name that the dialog proposes, and clicks the button of the dialog.</summary>
internal sealed class FileDialogAnswer : IDisposable
{
    private const uint SetText = 0x000C;
    private const uint GetText = 0x000D;
    private const uint Command = 0x0111;
    private const int Ok = 1;
    private const int Cancel = 2;

    // Ten seconds, and half a second.
    private const int MaxTries = 200;
    private const int TriesOfProposal = 10;

    private readonly DispatcherTimer _timer = new(DispatcherPriority.Input) { Interval = TimeSpan.FromMilliseconds(50) };

    // A dialog takes the main window as its owner while no window is active, and the owner has to be shown. The one of the test application can be a window that another test only made.
    private readonly Window _owner = new() { Width = 100.0, Height = 100.0, Left = -10000.0, Top = -10000.0, ShowActivated = false, ShowInTaskbar = false };
    private readonly Window? _previousMainWindow = Application.Current.MainWindow;
    private int _tries;

    /// <summary>Waits for a file dialog and answers it.</summary>
    /// <param name="path">
    /// The path, or <see langword="null"/> to cancel the dialog. A dialog that proposes a name does not take another one from here on Windows: it writes the file under its own name. Use
    /// <see cref="WithProposal"/> for it.
    /// </param>
    public FileDialogAnswer(string? path)
        : this(path is null ? Cancel : Ok, path is null ? static _ => true : dialog => HasName(dialog, path))
    { }

    private FileDialogAnswer(int button, Func<IntPtr, bool> isReady)
    {
        _owner.Show();
        Application.Current.MainWindow = _owner;

        _timer.Tick += (_, _) => Answer(button, isReady);
        _timer.Start();
    }

    /// <summary>Waits for a file dialog and confirms it with the folder and the name that it proposes.</summary>
    /// <returns>What answers the dialog.</returns>
    public static FileDialogAnswer WithProposal()
    {
        int tries = 0;

        // The dialog gets a moment to read its folder.
        return new FileDialogAnswer(Ok, dialog => GetName(dialog) is { Length: > 0 } && ++tries >= TriesOfProposal);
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

    private void Answer(int button, Func<IntPtr, bool> isReady)
    {
        IntPtr dialog = FindDialog();

        if (dialog == IntPtr.Zero)
            return;

        if (!isReady(dialog))
        {
            // A dialog that nobody answers would hold up the whole run. The test fails then, because the dialog was not answered.
            if (++_tries == MaxTries)
            {
                _timer.Stop();
                _ = PostMessage(dialog, Command, Cancel, IntPtr.Zero);
            }

            return;
        }

        _timer.Stop();
        WasAsked = true;
        _ = PostMessage(dialog, Command, button, IntPtr.Zero);
    }

    // Writes the path into the box of the file name. Only a later call finds it there, so a dialog that is not complete yet is not confirmed.
    private static bool HasName(IntPtr dialog, string path)
    {
        if (GetName(dialog) is not { } name)
            return false;

        if (name == path)
            return true;

        _ = SendMessage(FindNameBox(dialog), SetText, IntPtr.Zero, path);
        return false;
    }

    // The text in the box of the file name, or null while the dialog has no box.
    private static string? GetName(IntPtr dialog)
    {
        IntPtr box = FindNameBox(dialog);

        if (box == IntPtr.Zero)
            return null;

        char[] text = new char[1024];

        return new string(text, 0, (int)SendMessage(box, GetText, text.Length, text));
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

    // The box of the file name is inside a drop-down list, and under Wine it lies in the dialog itself. The search box and the address have boxes too.
    private static IntPtr FindNameBox(IntPtr dialog)
    {
        IntPtr found = IntPtr.Zero;

        _ = EnumChildWindows(dialog, (window, _) =>
        {
            if (!IsWindowVisible(window) || GetClass(window) != "Edit" || IsInAddress(window, dialog))
                return true;

            if (GetParent(window) != dialog && GetClass(GetParent(window)) != "ComboBox")
                return true;

            found = window;
            return false;
        }, IntPtr.Zero);

        return found;
    }

    private static bool IsInAddress(IntPtr window, IntPtr dialog)
    {
        for (IntPtr parent = GetParent(window); parent != IntPtr.Zero && parent != dialog; parent = GetParent(parent))
        {
            if (GetClass(parent) == "Address Band Root")
                return true;
        }

        return false;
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

    [DllImport("user32.dll")]
    private static extern IntPtr GetParent(IntPtr window);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr SendMessage(IntPtr window, uint message, IntPtr parameter, string text);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr SendMessage(IntPtr window, uint message, nint parameter, [Out] char[] text);

    [DllImport("user32.dll")]
    private static extern bool PostMessage(IntPtr window, uint message, nint parameter, IntPtr value);

    [DllImport("kernel32.dll")]
    private static extern uint GetCurrentThreadId();
}
