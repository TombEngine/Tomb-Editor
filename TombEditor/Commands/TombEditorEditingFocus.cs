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
/// The old key filter of the main window did not treat a key as a hotkey inside a text box, a password box or a combo box, unless the key had Ctrl or Alt (and was not
/// Ctrl+A, X, C or V). The key bindings decide that for each command and not for each key: a command whose keys all have Ctrl or Alt is declared
/// <see cref="KeyScope.Global"/>, any other command is <see cref="KeyScope.Editor"/>, and this probe is false in those three controls. The keys are not bound yet; the
/// old filter is still the only path of a key.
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
