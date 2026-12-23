#nullable enable

using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Input;

namespace TestSupport;

/// <summary>
/// Makes routed key events without a keyboard: the press and the modifiers that the keyboard device reports are what the test says, and an auto-repeat, a system key and a
/// dead key are shaped the way a real keyboard shapes them. No message is posted, no real key state is read, and no window needs the focus.
/// </summary>
/// <remarks>
/// <see cref="KeyEventArgs"/> has no public way to set the repeat flag, the system key or the dead key, so the helper calls the internal methods of WPF that the keyboard device calls (the
/// key bindings of the Toolkit test their key events the same way). It is the one place of the tests that makes key events this way; a change of those methods fails the test that uses them with
/// a message that names the method.
/// </remarks>
internal static class SyntheticKeyEvents
{
    /// <summary>
    /// Makes a key-down event, as the preview phase of a window sees it.
    /// </summary>
    /// <param name="source">The presentation source of the window that the event is raised on.</param>
    /// <param name="key">The key of the press: the real key, never <see cref="Key.System"/>.</param>
    /// <param name="modifiers">The modifiers that the keyboard device reports as held.</param>
    /// <param name="isRepeat"><see langword="true"/> for the event of a held key.</param>
    /// <param name="altGr"><see langword="true"/> to report the right Alt key and the left Control key, which is how Windows reports AltGr.</param>
    /// <param name="isDeadKey"><see langword="true"/> to shape the press as a dead key, whose real key is then <see cref="KeyEventArgs.DeadCharProcessedKey"/>.</param>
    /// <returns>The event, with <see cref="Keyboard.PreviewKeyDownEvent"/> as its routed event.</returns>
    public static KeyEventArgs KeyDown(PresentationSource source, Key key, ModifierKeys modifiers = ModifierKeys.None, bool isRepeat = false, bool altGr = false, bool isDeadKey = false)
    {
        KeyboardDevice device = SyntheticKeyboardDevice.Create(GetHeldKeys(modifiers, altGr));
        var e = new KeyEventArgs(device, source, Environment.TickCount, key) { RoutedEvent = Keyboard.PreviewKeyDownEvent };

        // A key pressed with Alt is a system key, which WPF reports as Key.System with the real key in SystemKey.
        if (!isDeadKey && (modifiers.HasFlag(ModifierKeys.Alt) || altGr))
            Invoke(e, "MarkSystem");

        if (isDeadKey)
            Invoke(e, "MarkDeadCharProcessed");

        if (isRepeat)
            Invoke(e, "SetRepeat", true);

        return e;
    }

    /// <summary>
    /// Presses a key on an element: the preview goes through its window, and the key down follows when nothing handled the preview.
    /// </summary>
    /// <param name="target">The element that has the keyboard focus in the test; it is in a window.</param>
    /// <param name="key">The key of the press.</param>
    /// <param name="modifiers">The modifiers that the keyboard device reports as held.</param>
    /// <returns><see langword="true"/> when something handled the key.</returns>
    public static bool Press(UIElement target, Key key, ModifierKeys modifiers = ModifierKeys.None)
    {
        PresentationSource source = PresentationSource.FromVisual(target) ?? throw new InvalidOperationException("The element is in no window.");
        KeyEventArgs e = KeyDown(source, key, modifiers);

        target.RaiseEvent(e);

        if (!e.Handled)
        {
            e.RoutedEvent = Keyboard.KeyDownEvent;
            target.RaiseEvent(e);
        }

        return e.Handled;
    }

    private static HashSet<Key> GetHeldKeys(ModifierKeys modifiers, bool altGr)
    {
        var held = new HashSet<Key>();

        if (modifiers.HasFlag(ModifierKeys.Control))
            held.Add(Key.LeftCtrl);

        if (modifiers.HasFlag(ModifierKeys.Shift))
            held.Add(Key.LeftShift);

        if (modifiers.HasFlag(ModifierKeys.Alt))
            held.Add(Key.LeftAlt);

        if (altGr)
        {
            held.Add(Key.LeftCtrl);
            held.Add(Key.RightAlt);
        }

        return held;
    }

    private static void Invoke(KeyEventArgs e, string method, params object[] arguments)
    {
        MethodInfo? target = typeof(KeyEventArgs).GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic)
            ?? throw new InvalidOperationException($"The internals of WPF changed: KeyEventArgs.{method} does not exist.");

        target.Invoke(e, arguments.Length == 0 ? null : arguments);
    }

    private sealed class SyntheticKeyboardDevice : KeyboardDevice
    {
        private HashSet<Key> _heldKeys = [];

        private SyntheticKeyboardDevice()
            : base(InputManager.Current)
        { }

        /// <summary>
        /// Makes a device that only answers which keys are held. The constructor of <see cref="KeyboardDevice"/> does not run: it would subscribe the device to the input of the thread for the
        /// rest of the process, where it would take part in the focus and the keys of every later test.
        /// </summary>
        public static SyntheticKeyboardDevice Create(HashSet<Key> heldKeys)
        {
            var device = (SyntheticKeyboardDevice)RuntimeHelpers.GetUninitializedObject(typeof(SyntheticKeyboardDevice));
            device._heldKeys = heldKeys;

            return device;
        }

        protected override KeyStates GetKeyStatesFromSystem(Key key)
            => _heldKeys.Contains(key) ? KeyStates.Down : KeyStates.None;
    }
}
