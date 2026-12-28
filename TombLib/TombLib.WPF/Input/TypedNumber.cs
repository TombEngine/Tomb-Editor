#nullable enable

using DarkUI.WPF.CustomControls;
using DarkUI.WPF.Extensions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace TombLib.WPF.Input;

/// <summary>
/// Takes over a number that is still being typed, before something changes the object that its box edits. A <see cref="NumericUpDown"/> does that itself when it loses the logical focus. It
/// keeps that focus while a shortcut runs, and while the keyboard is in another window, a menu or a floating panel; the number would then reach the object that is edited next.
/// </summary>
public static class TypedNumber
{
    /// <summary>Takes over the number of the box that has the keyboard focus.</summary>
    public static void Commit()
        => Commit(Keyboard.FocusedElement as DependencyObject);

    /// <summary>
    /// Takes over the number of the box that has the keyboard focus, and leaves a text alone that is no number yet, such as a minus sign. It is for a change that comes while the user types, which goes
    /// on afterwards.
    /// </summary>
    public static void CommitFinished()
    {
        var focused = Keyboard.FocusedElement as DependencyObject;

        if (focused.FindVisualAncestorOrSelf<NumericUpDown>() is { HasNumberText: true })
            Commit(focused);
    }

    /// <summary>Takes over the number of the box that an element belongs to.</summary>
    /// <param name="element">The element, which may be in no number box.</param>
    public static void Commit(DependencyObject? element)
    {
        // The box reads its text when the text part reports the end of the edit, and leaves a text alone that shows the value.
        if (element.FindVisualAncestorOrSelf<NumericUpDown>()?.TextBox is { } box)
            box.RaiseEvent(new RoutedEventArgs(UIElement.LostFocusEvent, box));
    }

    /// <summary>Takes over the numbers of a view whenever the keyboard goes elsewhere, also when their boxes keep the logical focus.</summary>
    /// <param name="view">The view with the number boxes.</param>
    public static void CommitWithoutKeyboard(UIElement view)
        => view.AddHandler(Keyboard.LostKeyboardFocusEvent, new KeyboardFocusChangedEventHandler(OnLostKeyboardFocus), true);

    private static void OnLostKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e)
    {
        // The menu of the box itself pastes at the caret, so the edit goes on there.
        if (e.OldFocus is TextBox box && (e.NewFocus as DependencyObject).FindVisualAncestorOrSelf<ContextMenu>()?.PlacementTarget != box)
            Commit(box);
    }
}
