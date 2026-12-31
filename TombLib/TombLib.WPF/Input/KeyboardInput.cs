#nullable enable

using DarkUI.WPF.CustomControls;
using DarkUI.WPF.Extensions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using TombLib.Input;

namespace TombLib.WPF.Input;

/// <summary>Identifies controls that own text editing and their keyboard shortcuts.</summary>
public static class KeyboardInput
{
    /// <summary>Gets directional keys used by continuous camera movement.</summary>
    public static EditorKey[] DirectionalCameraKeys { get; } = [EditorKey.Up, EditorKey.Down, EditorKey.Left, EditorKey.Right, EditorKey.PageUp, EditorKey.PageDown];

    /// <summary>Gets whether the event source belongs to an editable text or numeric control.</summary>
    public static bool IsEditingText(DependencyObject? source)
    {
        while (source is FrameworkContentElement content)
            source = content.Parent;

        if (source is null)
            return false;

        return source.FindVisualAncestorOrSelf<TextBoxBase>() is not null ||
               source.FindVisualAncestorOrSelf<PasswordBox>() is not null ||
               source.FindVisualAncestorOrSelf<NumericUpDown>() is not null ||
               source.FindVisualAncestorOrSelf<ComboBox>() is { IsEditable: true };
    }

    /// <summary>
    /// Gets whether a key belongs to the drop-down list that it is pressed on, open or closed: such a list takes letters to find an entry, so they must not run a plain-letter shortcut.
    /// </summary>
    /// <remarks>
    /// Keys with Ctrl, Alt or the Windows key stay shortcuts, and Escape belongs to the list only while it is open.
    /// </remarks>
    /// <param name="source">The element that the key is pressed on, which can be in the drop-down.</param>
    /// <param name="key">The key.</param>
    /// <param name="modifiers">The modifier keys that are held.</param>
    public static bool IsListKey(DependencyObject? source, Key key, ModifierKeys modifiers)
    {
        if ((modifiers & ~ModifierKeys.Shift) is not ModifierKeys.None)
            return false;

        return source.FindAncestorOrSelf<ComboBox>() is { } list && (key is not Key.Escape || list.IsDropDownOpen);
    }
}
