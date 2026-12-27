#nullable enable

using Keys = TombLib.Input.EditorKey;
using Nickelony.Toolkit.KeyBindings;
using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Linq;
using TombLib.WPF.Input;

namespace TombEditor.Commands;

/// <summary>
/// Maps the keys of the legacy hotkeys (<see cref="Keys"/>, the virtual key codes of Windows) to the keys of the key bindings (<see cref="KeyCode"/>).
/// </summary>
/// <remarks>
/// <para>
/// The legacy keys name a key by the character that the keyboard layout gives it, which is a stroke of the kind <see cref="KeyStrokeKind.Character"/>; the map keeps that, and
/// it changes no key. <see cref="KeyCode"/> names an OEM key by the unshifted character that the US layout gives it, so <c>Oemplus</c> is <see cref="KeyCode.Equals"/>, <c>OemMinus</c>
/// is <see cref="KeyCode.Minus"/>, <c>Oem3</c> is <see cref="KeyCode.Grave"/>, <c>Oem5</c> is <see cref="KeyCode.Backslash"/>, and so on.
/// </para>
/// <para>
/// A key that the key bindings cannot hold has no entry: CapsLock, ScrollLock and NumLock (the key bindings leave out the lock keys), the mouse buttons and the keys that only a
/// modifier or an input method uses. A hotkey on one of them is not migrated (see <see cref="HotkeyXmlMigration"/>).
/// </para>
/// </remarks>
internal static class EditorKeyMap
{
    private static readonly FrozenDictionary<Keys, KeyCode> s_codes = Create();
    private static readonly FrozenDictionary<KeyCode, Keys> s_keys = s_codes.ToFrozenDictionary(static pair => pair.Value, static pair => pair.Key);

    /// <summary>Gets every legacy key that has a key in the key bindings.</summary>
    public static IReadOnlyCollection<Keys> MappedKeys => s_codes.Keys;

    /// <summary>
    /// Finds the key of the key bindings that stands for a legacy key.
    /// </summary>
    /// <param name="key">The key without its modifiers.</param>
    /// <param name="code">The key of the key bindings.</param>
    /// <returns><see langword="true"/> when there is one.</returns>
    public static bool TryGetKeyCode(Keys key, out KeyCode code)
        => s_codes.TryGetValue(key & Keys.KeyCode, out code);

    /// <summary>
    /// Finds the legacy key that stands for a key of a stroke, with the modifiers of the stroke: the reverse of <see cref="TryCreateStroke"/>, for the code that still reads the keys as the old
    /// table held them (the 3D view ends the highlight of a split when the key of its command is released).
    /// </summary>
    /// <param name="stroke">The stroke. A stroke by position names the key of the US layout at that place, which is the legacy key of the US layout.</param>
    /// <param name="keys">The legacy key with the flags of the modifiers.</param>
    /// <returns><see langword="true"/> when the key and the modifiers have a legacy key; a stroke with the Windows key has none.</returns>
    public static bool TryGetEditorKey(KeyStroke stroke, out Keys keys)
    {
        keys = Keys.None;

        if (stroke.Modifiers.HasFlag(KeyModifiers.Meta) || !s_keys.TryGetValue(stroke.Key, out Keys key))
            return false;

        keys = key;

        if (stroke.Modifiers.HasFlag(KeyModifiers.Control))
            keys |= Keys.Control;

        if (stroke.Modifiers.HasFlag(KeyModifiers.Shift))
            keys |= Keys.Shift;

        if (stroke.Modifiers.HasFlag(KeyModifiers.Alt))
            keys |= Keys.Alt;

        return true;
    }

    /// <summary>
    /// Tells whether a command can have a stroke: the plain arrows and page keys move the camera and are never the key of a command.
    /// </summary>
    /// <param name="stroke">The stroke.</param>
    /// <returns><see langword="true"/> when it can.</returns>
    public static bool CanBeCommandKey(KeyStroke stroke)
        => TryGetEditorKey(stroke, out Keys keys) && !KeyboardInput.DirectionalCameraKeys.Contains(keys);

    /// <summary>
    /// Makes the stroke of the kind <see cref="KeyStrokeKind.Character"/> for a legacy key with its modifiers.
    /// </summary>
    /// <param name="keys">The key and its modifiers.</param>
    /// <param name="stroke">The stroke.</param>
    /// <returns><see langword="true"/> when the key has a key in the key bindings and the key bindings accept the stroke.</returns>
    public static bool TryCreateStroke(Keys keys, out KeyStroke stroke)
    {
        stroke = default;

        if (!TryGetKeyCode(keys, out KeyCode code))
            return false;

        KeyModifiers modifiers = KeyModifiers.None;

        if (keys.HasFlag(Keys.Control))
            modifiers |= KeyModifiers.Control;

        if (keys.HasFlag(Keys.Shift))
            modifiers |= KeyModifiers.Shift;

        if (keys.HasFlag(Keys.Alt))
            modifiers |= KeyModifiers.Alt;

        // The constructor refuses a stroke that the key bindings cannot hold; there is no public way to ask first.
        try
        {
            stroke = new KeyStroke(code, modifiers, KeyStrokeKind.Character);

            return true;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    private static FrozenDictionary<Keys, KeyCode> Create()
    {
        var map = new Dictionary<Keys, KeyCode>
        {
            [Keys.Cancel] = KeyCode.Cancel,
            [Keys.Back] = KeyCode.Backspace,
            [Keys.Tab] = KeyCode.Tab,
            [Keys.Clear] = KeyCode.Clear,
            [Keys.Return] = KeyCode.Enter,
            [Keys.Pause] = KeyCode.Pause,
            [Keys.KanaMode] = KeyCode.KanaMode,
            [Keys.JunjaMode] = KeyCode.JunjaMode,
            [Keys.FinalMode] = KeyCode.FinalMode,
            [Keys.HanjaMode] = KeyCode.HanjaMode,
            [Keys.Escape] = KeyCode.Escape,
            [Keys.IMEConvert] = KeyCode.ImeConvert,
            [Keys.IMENonconvert] = KeyCode.ImeNonConvert,
            [Keys.IMEAccept] = KeyCode.ImeAccept,
            [Keys.IMEModeChange] = KeyCode.ImeModeChange,
            [Keys.Space] = KeyCode.Space,
            [Keys.PageUp] = KeyCode.PageUp,
            [Keys.PageDown] = KeyCode.PageDown,
            [Keys.End] = KeyCode.End,
            [Keys.Home] = KeyCode.Home,
            [Keys.Left] = KeyCode.Left,
            [Keys.Up] = KeyCode.Up,
            [Keys.Right] = KeyCode.Right,
            [Keys.Down] = KeyCode.Down,
            [Keys.Select] = KeyCode.Select,
            [Keys.Print] = KeyCode.Print,
            [Keys.Execute] = KeyCode.Execute,
            [Keys.PrintScreen] = KeyCode.PrintScreen,
            [Keys.Insert] = KeyCode.Insert,
            [Keys.Delete] = KeyCode.Delete,
            [Keys.Help] = KeyCode.Help,
            [Keys.Apps] = KeyCode.Apps,
            [Keys.Sleep] = KeyCode.Sleep,
            [Keys.Multiply] = KeyCode.Multiply,
            [Keys.Add] = KeyCode.Add,
            [Keys.Separator] = KeyCode.Separator,
            [Keys.Subtract] = KeyCode.Subtract,
            [Keys.Decimal] = KeyCode.Decimal,
            [Keys.Divide] = KeyCode.Divide,
            [Keys.BrowserBack] = KeyCode.BrowserBack,
            [Keys.BrowserForward] = KeyCode.BrowserForward,
            [Keys.BrowserRefresh] = KeyCode.BrowserRefresh,
            [Keys.BrowserStop] = KeyCode.BrowserStop,
            [Keys.BrowserSearch] = KeyCode.BrowserSearch,
            [Keys.BrowserFavorites] = KeyCode.BrowserFavorites,
            [Keys.BrowserHome] = KeyCode.BrowserHome,
            [Keys.VolumeMute] = KeyCode.VolumeMute,
            [Keys.VolumeDown] = KeyCode.VolumeDown,
            [Keys.VolumeUp] = KeyCode.VolumeUp,
            [Keys.MediaNextTrack] = KeyCode.MediaNextTrack,
            [Keys.MediaPreviousTrack] = KeyCode.MediaPreviousTrack,
            [Keys.MediaStop] = KeyCode.MediaStop,
            [Keys.MediaPlayPause] = KeyCode.MediaPlayPause,
            [Keys.LaunchMail] = KeyCode.LaunchMail,
            [Keys.SelectMedia] = KeyCode.SelectMedia,
            [Keys.LaunchApplication1] = KeyCode.LaunchApplication1,
            [Keys.LaunchApplication2] = KeyCode.LaunchApplication2,

            // The OEM keys by the unshifted character of the US layout (Oem1 is the semicolon key, Oem2 the slash key, and so on).
            [Keys.Oem1] = KeyCode.Semicolon,
            [Keys.Oemplus] = KeyCode.Equals,
            [Keys.Oemcomma] = KeyCode.Comma,
            [Keys.OemMinus] = KeyCode.Minus,
            [Keys.OemPeriod] = KeyCode.Period,
            [Keys.Oem2] = KeyCode.Slash,
            [Keys.Oem3] = KeyCode.Grave,
            [Keys.Oem4] = KeyCode.LeftBracket,
            [Keys.Oem5] = KeyCode.Backslash,
            [Keys.Oem6] = KeyCode.RightBracket,
            [Keys.Oem7] = KeyCode.Apostrophe,
            [Keys.Oem8] = KeyCode.Oem8,
            [Keys.Oem102] = KeyCode.IntlBackslash
        };

        // The digits, the letters, the numeric keypad and the function keys have the same names in both sets.
        for (int digit = 0; digit <= 9; digit++)
        {
            map[Enum.Parse<Keys>("D" + digit)] = Enum.Parse<KeyCode>("D" + digit);
            map[Enum.Parse<Keys>("NumPad" + digit)] = Enum.Parse<KeyCode>("NumPad" + digit);
        }

        for (char letter = 'A'; letter <= 'Z'; letter++)
            map[Enum.Parse<Keys>(letter.ToString())] = Enum.Parse<KeyCode>(letter.ToString());

        for (int number = 1; number <= 24; number++)
            map[Enum.Parse<Keys>("F" + number)] = Enum.Parse<KeyCode>("F" + number);

        return map.ToFrozenDictionary();
    }
}
