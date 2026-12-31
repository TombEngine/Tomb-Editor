using System;
using System.Runtime.InteropServices;
using TombLib.Extensions;
using TombLib.Extensions.Hosting;

namespace TombLib.Workbench.Wpf.Extensions;

/// <summary>
/// Reads the keys as they were at the message that the program works on, also while a native child window has the focus, where WPF knows none.
/// </summary>
internal sealed class HeldKeysReader : IHeldKeys
{
    private const byte Down = 0x80;

    // Below these numbers of Windows are the buttons of the mouse.
    private const int FirstKey = 0x08;
    private const int Shift = 0x10;
    private const int Control = 0x11;
    private const int Alt = 0x12;
    private const int FirstSidedKey = 0xA0;
    private const int LastSidedKey = 0xA5;

    /// <inheritdoc />
    public HeldKeys Read()
    {
        var keys = new byte[256];

        return GetKeyboardState(keys) ? Read(keys) : HeldKeys.None;
    }

    /// <summary>Finds the modifier keys among all keys.</summary>
    /// <param name="keys">The state of each key by its number in Windows.</param>
    /// <returns>The keys, or none when another key is down too.</returns>
    internal static HeldKeys Read(ReadOnlySpan<byte> keys)
    {
        for (int key = FirstKey; key < keys.Length; key++)
        {
            if ((keys[key] & Down) != 0 && key is not (Shift or Control or Alt or (>= FirstSidedKey and <= LastSidedKey)))
                return HeldKeys.None;
        }

        HeldKeys held = HeldKeys.None;

        if ((keys[Shift] & Down) != 0)
            held |= HeldKeys.Shift;

        if ((keys[Control] & Down) != 0)
            held |= HeldKeys.Control;

        if ((keys[Alt] & Down) != 0)
            held |= HeldKeys.Alt;

        return held;
    }

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetKeyboardState([Out] byte[] keys);
}
