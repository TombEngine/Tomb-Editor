#nullable enable

using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using TombLib.Workbench.Keys;

namespace TombEditor.Commands;

/// <summary>
/// Tells the key bindings whether the keyboard focus is outside a text input, which opens the editor tier of the key bindings for the commands that are declared
/// <see cref="KeyScope.Editor"/>.
/// </summary>
/// <remarks>
/// <para>
/// The old key filter of the main window (<c>MainWindow.Hotkeys.cs</c>, <c>FocusedControlSupportsTextInput</c>) did not run a key as a hotkey inside a text box, a password box or a
/// combo box when the key was <em>text relevant</em>. That test is a bit test on the key and the modifiers, written as <c>keyData.HasFlag(Keys.Control | Keys.A)</c> (and the same for X, C and
/// V), and it is not the test for Ctrl+A, X, C and V that its author meant: <c>HasFlag</c> asks whether all the bits are set, so any Ctrl chord whose key code holds the bits of A (0x41),
/// X (0x58), C (0x43) or V (0x56) is text relevant, among them Ctrl+S, Ctrl+O, Ctrl+Z and Ctrl+Y, while Ctrl+N and Ctrl+F are not. A key with no Ctrl and no Alt is text relevant too.
/// </para>
/// <para>
/// The key bindings decide that for each command and not for each key: a command is declared <see cref="KeyScope.Global"/> only when every default key of it is not text relevant,
/// and <see cref="KeyScope.Editor"/> otherwise (<see cref="TombEditorKeyContributor"/>), and this probe is false in those three controls. The scope of a command therefore
/// reproduces the old filter for the default keys, and a key that the user binds later follows the scope of its command. The probe is not wired to any key yet: the old filter is
/// still the only path of a key.
/// </para>
/// </remarks>
public sealed class TombEditorEditingFocus : IEditorFocusProbe
{
    private readonly Func<IInputElement?> _getFocusedElement;

    /// <summary>
    /// Initializes a new instance of the <see cref="TombEditorEditingFocus"/> class over the keyboard focus.
    /// </summary>
    public TombEditorEditingFocus()
        : this(static () => Keyboard.FocusedElement) { }

    /// <summary>
    /// Initializes a new instance of the <see cref="TombEditorEditingFocus"/> class over a source of the focused element, for a test.
    /// </summary>
    /// <param name="getFocusedElement">Returns the element that has the keyboard focus, or <see langword="null"/> for none.</param>
    public TombEditorEditingFocus(Func<IInputElement?> getFocusedElement)
        => _getFocusedElement = getFocusedElement;

    /// <inheritdoc />
    public bool IsEditorFocused
        => _getFocusedElement() is not (TextBoxBase or PasswordBox or ComboBox);
}
