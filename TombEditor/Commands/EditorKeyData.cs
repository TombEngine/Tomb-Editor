#nullable enable

using Keys = TombLib.Input.EditorKey;
using Nickelony.Toolkit.KeyBindings.Wpf;
using System.Windows.Input;

namespace TombEditor.Commands;

/// <summary>
/// Reads a WPF key event as the key data of the old key filter: the virtual key code of the key with the flags of the modifiers that are held.
/// </summary>
/// <remarks>
/// The old filter of the main window (<c>MainWindow.Hotkeys.cs</c>) read the key from <c>wParam</c> of the key message and the modifiers from the keyboard state, so a modifier key alone has the
/// generic code of the key (<see cref="Keys.ControlKey"/>, <see cref="Keys.ShiftKey"/>, <see cref="Keys.Menu"/>), not the code of its side. The gate of the key router needs the same value,
/// because its rules are written over it (the text rule is a bit test on it).
/// </remarks>
internal static class EditorKeyData
{
    /// <summary>
    /// Gets the key data of a key-down event.
    /// </summary>
    /// <param name="e">The event. The key is the real key of a system key and of a key that an accent processed (<see cref="KeyEventArgsExtensions.GetPressedKey"/>).</param>
    /// <returns>The virtual key code and the modifiers.</returns>
    public static Keys From(KeyEventArgs e)
    {
        Key key = e.GetPressedKey();

        Keys keyCode = key switch
        {
            Key.LeftCtrl or Key.RightCtrl => Keys.ControlKey,
            Key.LeftShift or Key.RightShift => Keys.ShiftKey,
            Key.LeftAlt or Key.RightAlt => Keys.Menu,
            _ => (Keys)KeyInterop.VirtualKeyFromKey(key)
        };

        ModifierKeys modifiers = e.KeyboardDevice.Modifiers;
        Keys result = keyCode;

        if (modifiers.HasFlag(ModifierKeys.Control))
            result |= Keys.Control;

        if (modifiers.HasFlag(ModifierKeys.Shift))
            result |= Keys.Shift;

        // The key of Alt always has Alt in the old key data, whatever the device reports for it (a tap of Alt must never go unnoticed as an unhandled press).
        if (modifiers.HasFlag(ModifierKeys.Alt) || key is Key.LeftAlt or Key.RightAlt)
            result |= Keys.Alt;

        return result;
    }
}
