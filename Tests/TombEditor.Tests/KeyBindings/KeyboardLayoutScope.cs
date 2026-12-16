using System.Globalization;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using System.Windows.Threading;

namespace TombEditor.Tests.KeyBindings;

/// <summary>
/// Makes a keyboard layout the layout of the calling thread for a while, and gives the previous one back. It changes the layout of that thread and no other: no key is pressed, no window is
/// activated, and the layout list of the user is as it was afterwards.
/// </summary>
/// <remarks>
/// Run it on a thread of the test that nothing else uses, because a thread keeps its layout until it is changed. The layout is loaded without activating it for the process (no flag),
/// activated for the thread, and unloaded at the end when this scope loaded it.
/// </remarks>
internal sealed class KeyboardLayoutScope : IDisposable
{
    private const uint KlfNoTellShell = 0x80;

    private readonly IntPtr _previous;
    private readonly IntPtr _loaded;
    private readonly bool _unloadOnDispose;

    /// <summary>Activates a layout for the calling thread.</summary>
    /// <param name="layoutId">The eight digits of the layout, such as <c>0000040C</c> for the French layout.</param>
    public KeyboardLayoutScope(string layoutId)
    {
        _previous = GetKeyboardLayout(0);

        IntPtr[] before = GetLayouts();

        // KLF_NOTELLSHELL: the shell is not told of the load. That may not keep the layout out of the input switcher (not verified), and a run that is killed before the unload can leave it there
        // until the session ends; the layouts are those that Windows ships.
        _loaded = LoadKeyboardLayout(layoutId, KlfNoTellShell);

        if (_loaded == IntPtr.Zero)
            throw new InvalidOperationException($"The keyboard layout {layoutId} cannot be loaded (error {Marshal.GetLastWin32Error()}).");

        _unloadOnDispose = !before.Contains(_loaded);

        if (ActivateKeyboardLayout(_loaded, 0) == IntPtr.Zero)
            throw new InvalidOperationException($"The keyboard layout {layoutId} cannot be activated for the test thread (error {Marshal.GetLastWin32Error()}).");

        int language = (int)((long)GetKeyboardLayout(0) & 0xFFFF);
        int expected = int.Parse(layoutId[^4..], NumberStyles.HexNumber, CultureInfo.InvariantCulture);

        if (language != expected)
            throw new InvalidOperationException($"The test thread has the layout of language 0x{language:X4} and not 0x{expected:X4}.");
    }

    /// <summary>
    /// Runs a body on a thread of its own with a keyboard layout active, and gives the layout back. The body creates its own windows, which need no application.
    /// </summary>
    /// <param name="layoutId">The eight digits of the layout.</param>
    /// <param name="body">The body. An exception of it, an inconclusive result included, is thrown again on the caller.</param>
    public static void Run(string layoutId, Action body)
    {
        ExceptionDispatchInfo? failure = null;

        var thread = new Thread(() =>
        {
            try
            {
                using var layout = new KeyboardLayoutScope(layoutId);

                body();
            }
            catch (Exception exception)
            {
                failure = ExceptionDispatchInfo.Capture(exception);
            }
            finally
            {
                Dispatcher.CurrentDispatcher.InvokeShutdown();
            }
        })
        {
            Name = "Keyboard layout test " + layoutId
        };

        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();

        failure?.Throw();
    }

    public void Dispose()
    {
        ActivateKeyboardLayout(_previous, 0);

        if (_unloadOnDispose)
            UnloadKeyboardLayout(_loaded);
    }

    private static IntPtr[] GetLayouts()
    {
        int count = GetKeyboardLayoutList(0, null);
        var layouts = new IntPtr[count];

        GetKeyboardLayoutList(count, layouts);

        return layouts;
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr LoadKeyboardLayout(string layoutId, uint flags);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr ActivateKeyboardLayout(IntPtr layout, uint flags);

    [DllImport("user32.dll")]
    private static extern IntPtr GetKeyboardLayout(uint threadId);

    [DllImport("user32.dll")]
    private static extern int GetKeyboardLayoutList(int count, [Out] IntPtr[]? layouts);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool UnloadKeyboardLayout(IntPtr layout);
}
