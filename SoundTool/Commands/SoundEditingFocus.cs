#nullable enable

using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using TombLib.Workbench.Keys;

namespace SoundTool.Commands;

/// <summary>
/// Tells the key bindings whether the keyboard focus is on the sounds and not in a text input, which opens the editor tier of the key bindings
/// for the commands that are declared <see cref="KeyScope.Editor"/>.
/// </summary>
/// <remarks>
/// <para>
/// The editor tier of the workbench answers every command while the probe says yes, and the global tier answers the commands declared
/// <see cref="KeyScope.Global"/> wherever the focus is. The default probe (<c>EditorKeyScope</c>) says yes inside a control that is marked as an editor,
/// which suits a code editor. SoundTool needs the opposite for Copy and Paste: they act on the sounds window-wide, and a text box keeps them for its text.
/// So the probe here says yes everywhere except inside a <see cref="TextBoxBase"/> or a <see cref="PasswordBox"/>, and the commands that must not take
/// the keys of a text input (Copy, Paste, and later Undo and Redo) are declared <see cref="KeyScope.Editor"/>. The file, search and application
/// commands are <see cref="KeyScope.Global"/> and work in a text box as well, as the window-level key bindings did before.
/// </para>
/// <para>The same rule is what the earlier code of the window (<c>OnPreviewKeyDown</c>) applied.</para>
/// </remarks>
public sealed class SoundEditingFocus : IEditorFocusProbe
{
    private readonly Func<IInputElement?> _getFocusedElement;

    /// <summary>
    /// Initializes a new instance of the <see cref="SoundEditingFocus"/> class over the keyboard focus.
    /// </summary>
    public SoundEditingFocus()
        : this(static () => Keyboard.FocusedElement) { }

    /// <summary>
    /// Initializes a new instance of the <see cref="SoundEditingFocus"/> class over a source of the focused element, for a test.
    /// </summary>
    /// <param name="getFocusedElement">Returns the element that has the keyboard focus, or <see langword="null"/> for none.</param>
    public SoundEditingFocus(Func<IInputElement?> getFocusedElement)
        => _getFocusedElement = getFocusedElement;

    /// <inheritdoc />
    public bool IsEditorFocused
        => _getFocusedElement() is not (TextBoxBase or PasswordBox);
}
