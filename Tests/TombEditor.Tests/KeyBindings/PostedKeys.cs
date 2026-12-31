using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;

namespace TombEditor.Tests.KeyBindings;

/// <summary>
/// Posts key messages to a window of the test process and fakes the modifier state of the calling thread, so a key reaches the window the way the keyboard sends it, and no real input is involved.
/// </summary>
/// <remarks>
/// <para>
/// <c>PostMessage</c> to a window handle puts the message in the queue of the thread that owns the window: it cannot reach another program, and it needs neither the foreground nor the focus.
/// The modifiers are the state table of the calling thread (<c>SetKeyboardState</c>), which <c>GetKeyState</c> reads; the keyboard of the user is untouched. The previous table is given back by
/// <see cref="Dispose"/>.
/// </para>
/// </remarks>
internal sealed class PostedKeys : IDisposable
{
    public const int WmKeyDown = 0x0100;
    public const int WmKeyUp = 0x0101;
    public const int WmSysKeyDown = 0x0104;
    public const int WmSysKeyUp = 0x0105;
    public const int WmChar = 0x0102;
    public const int WmSysChar = 0x0106;

    private const int VkShift = 0x10;
    private const int VkControl = 0x11;
    private const int VkMenu = 0x12;
    private const int VkLeftShift = 0xA0;
    private const int VkLeftControl = 0xA2;
    private const int VkLeftMenu = 0xA4;
    private const int VkRightMenu = 0xA5;

    private readonly byte[] _previous = new byte[256];

    public PostedKeys()
        => GetKeyboardState(_previous);

    /// <summary>Makes the calling thread read these modifiers as held, and the others as released.</summary>
    /// <param name="control">Control.</param>
    /// <param name="shift">Shift.</param>
    /// <param name="alt">The left Alt key.</param>
    /// <param name="altGr">The right Alt key, which with the left Control key is how Windows reports AltGr.</param>
    public void Hold(bool control = false, bool shift = false, bool alt = false, bool altGr = false)
    {
        byte[] state = new byte[256];

        GetKeyboardState(state);

        Set(state, VkControl, control || altGr);
        Set(state, VkLeftControl, control || altGr);
        Set(state, VkShift, shift);
        Set(state, VkLeftShift, shift);
        Set(state, VkMenu, alt || altGr);
        Set(state, VkLeftMenu, alt);
        Set(state, VkRightMenu, altGr);
        SetKeyboardState(state);
    }

    /// <summary>Posts a key message to a window.</summary>
    /// <param name="window">The handle of the window, which belongs to a thread of this process.</param>
    /// <param name="message">One of the <c>Wm</c> constants.</param>
    /// <param name="virtualKey">The virtual key code.</param>
    /// <param name="isRepeat"><see langword="true"/> for the message of a held key (bit 30 of the flags).</param>
    public static void Post(IntPtr window, int message, int virtualKey, bool isRepeat = false)
    {
        bool isUp = message is WmKeyUp or WmSysKeyUp;
        uint flags = 1u | ((isRepeat || isUp) ? 1u << 30 : 0u) | (isUp ? 1u << 31 : 0u) | (message is WmSysKeyDown or WmSysKeyUp ? 1u << 29 : 0u);

        if (!PostMessage(window, (uint)message, (IntPtr)virtualKey, (IntPtr)(long)flags))
            throw new InvalidOperationException("The key message could not be posted: " + Marshal.GetLastWin32Error());
    }

    /// <summary>Sends a character message to a window of the calling thread and waits for its window procedure, as <c>DispatchMessage</c> does for the message that <c>TranslateMessage</c> made after a key-down.</summary>
    /// <param name="window">The handle of the window.</param>
    /// <param name="message"><see cref="WmChar"/> or <see cref="WmSysChar"/>.</param>
    /// <param name="character">The character.</param>
    public static void SendChar(IntPtr window, int message, char character)
        => SendMessage(window, (uint)message, (IntPtr)character, (IntPtr)1);

    /// <summary>Sends a key message to its window and waits for the window procedure, as <c>DispatchMessage</c> does.</summary>
    /// <param name="window">The handle of the window.</param>
    /// <param name="message">The message.</param>
    public static void Send(IntPtr window, MSG message)
        => SendMessage(window, (uint)message.message, message.wParam, message.lParam);

    /// <summary>
    /// Raises the key-down events of a message on an element the way WPF does before it dispatches the message, while the native window of the element has the focus of an active window.
    /// </summary>
    /// <param name="target">The element that hosts the native window.</param>
    /// <param name="message">The message, which WPF gives to the handlers as <see cref="ComponentDispatcher.CurrentKeyboardMessage"/>.</param>
    /// <param name="key">The key of the message.</param>
    public static void RouteAsWpf(UIElement target, MSG message, Key key)
    {
        // Only WPF itself sets the message of the moment, and it does so only for an active window, which a test must not make.
        PropertyInfo current = typeof(ComponentDispatcher).GetProperty("UnsecureCurrentKeyboardMessage", BindingFlags.Static | BindingFlags.NonPublic)
            ?? throw new InvalidOperationException("ComponentDispatcher has no UnsecureCurrentKeyboardMessage.");
        object? previous = current.GetValue(null);

        current.SetValue(null, message);

        try
        {
            var args = new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(target)!, message.time, key) { RoutedEvent = Keyboard.PreviewKeyDownEvent };

            target.RaiseEvent(args);

            if (!args.Handled)
            {
                args.RoutedEvent = Keyboard.KeyDownEvent;
                target.RaiseEvent(args);
            }
        }
        finally
        {
            current.SetValue(null, previous);
        }
    }

    public void Dispose()
        => SetKeyboardState(_previous);

    private static void Set(byte[] state, int virtualKey, bool down)
        => state[virtualKey] = down ? (byte)0x80 : (byte)0;

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool PostMessage(IntPtr window, uint message, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern IntPtr SendMessage(IntPtr window, uint message, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetKeyboardState([Out] byte[] state);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetKeyboardState([In] byte[] state);
}
