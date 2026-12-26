using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Media3D;
using TombLib.Workbench.Keys;

namespace TombLib.Workbench.Wpf.Input;

/// <summary>
/// Marks the controls that count as editors for the key dispatch, and reads the keyboard focus against the marks.
/// </summary>
/// <remarks>
/// An editor control sets <see cref="IsEditorProperty"/> to <see langword="true"/>. The focus is in an editor when the focused
/// element, or an ancestor of it, carries the mark, so the mark works for a whole editor view (find bar included) and for
/// floating dock windows, which have a visual tree of their own.
/// </remarks>
public sealed class EditorKeyScope : IEditorFocusProbe
{
    /// <summary>Identifies the attached property that marks a control as an editor surface.</summary>
    public static readonly DependencyProperty IsEditorProperty = DependencyProperty.RegisterAttached(
        "IsEditor",
        typeof(bool),
        typeof(EditorKeyScope),
        new PropertyMetadata(false));

    /// <inheritdoc />
    public bool IsEditorFocused
        => Keyboard.FocusedElement is DependencyObject focused && IsInEditor(focused);

    /// <summary>Gets a value that tells whether a control is marked as an editor surface.</summary>
    /// <param name="element">The control to read.</param>
    /// <returns><see langword="true"/> when the control carries the mark.</returns>
    public static bool GetIsEditor(DependencyObject element)
        => (bool)element.GetValue(IsEditorProperty);

    /// <summary>Marks or unmarks a control as an editor surface.</summary>
    /// <param name="element">The control to mark.</param>
    /// <param name="value"><see langword="true"/> to mark the control.</param>
    public static void SetIsEditor(DependencyObject element, bool value)
        => element.SetValue(IsEditorProperty, value);

    /// <summary>Determines whether an element, or one of its ancestors, is marked as an editor surface.</summary>
    /// <param name="element">The element to start from, usually the keyboard-focused one.</param>
    /// <returns><see langword="true"/> when the element is inside an editor surface.</returns>
    public static bool IsInEditor(DependencyObject element)
    {
        for (DependencyObject? current = element; current is not null; current = GetParent(current))
        {
            if (GetIsEditor(current))
                return true;
        }

        return false;
    }

    // Content elements (the text inside a document) have no visual parent, and popups reach their owner through the logical tree.
    private static DependencyObject? GetParent(DependencyObject element)
    {
        if (element is ContentElement contentElement)
            return ContentOperations.GetParent(contentElement) ?? LogicalTreeHelper.GetParent(contentElement);

        if (element is Visual or Visual3D)
            return VisualTreeHelper.GetParent(element) ?? LogicalTreeHelper.GetParent(element);

        return LogicalTreeHelper.GetParent(element);
    }
}
