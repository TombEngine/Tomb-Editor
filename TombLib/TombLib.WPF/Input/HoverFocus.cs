#nullable enable

using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace TombLib.WPF.Input;

/// <summary>
/// The rule for views that take the keyboard focus when the mouse moves over them, such as the 3D view and the 2D map, and that the 3D view uses to pass on the keys that are not its own.
/// </summary>
public static class HoverFocus
{
    /// <summary>
    /// Tells whether a view may take the keyboard focus because the mouse moved over it. It may not while the user types in a text input, or while the focus is in another window of
    /// the program, such as a popup: the command palette is a popup over the editor, and the pointer crosses the views under it.
    /// </summary>
    /// <param name="view">The view that the mouse entered.</param>
    /// <returns><see langword="true"/> when the view may take the focus.</returns>
    public static bool MayTake(Visual view)
    {
        if (Keyboard.FocusedElement is not DependencyObject focused)
            return true;

        if (focused is TextBoxBase or PasswordBox)
            return false;

        return PresentationSource.FromDependencyObject(focused) is not { } source || ReferenceEquals(source, PresentationSource.FromVisual(view));
    }
}
