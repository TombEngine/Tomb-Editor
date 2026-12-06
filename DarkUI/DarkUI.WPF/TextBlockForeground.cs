using System.Windows;

namespace DarkUI.WPF;

/// <summary>
/// Lets the text of a template follow the foreground of its row instead of the foreground of the implicit <c>TextBlock</c> style.
/// </summary>
/// <remarks>
/// The implicit style sets <c>Foreground</c>, and a style value beats an inherited value, so text inside a row that changes its
/// foreground (a selected row on a light-on-dark selection) would keep the default text colour. Setting
/// <see cref="InheritProperty"/> to <see langword="true"/> on the root of the template, or on the row itself, makes every
/// <c>TextBlock</c> below take the foreground of its nearest <c>Control</c> ancestor. The property is inherited, so it is set once.
/// Nothing changes for a template that does not set it.
/// </remarks>
public static class TextBlockForeground
{
    /// <summary>Identifies the attached property that makes text take the foreground of its nearest control.</summary>
    public static readonly DependencyProperty InheritProperty = DependencyProperty.RegisterAttached(
        "Inherit",
        typeof(bool),
        typeof(TextBlockForeground),
        new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.Inherits));

    /// <summary>
    /// Identifies the attached property that tells text that it sits in a selected item. The templates of the list box item, the data grid row and the tree view item set it while the
    /// item is selected, and the <c>MutedText</c> style reads it: muted text on the selection fill takes the foreground of its item.
    /// </summary>
    public static readonly DependencyProperty InSelectedItemProperty = DependencyProperty.RegisterAttached(
        "InSelectedItem",
        typeof(bool),
        typeof(TextBlockForeground),
        new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.Inherits));

    /// <summary>Gets a value that tells whether text below an element sits in a selected item.</summary>
    /// <param name="element">The element to read.</param>
    /// <returns><see langword="true"/> when the text sits in a selected item.</returns>
    public static bool GetInSelectedItem(DependencyObject element)
        => (bool)element.GetValue(InSelectedItemProperty);

    /// <summary>Sets whether text below an element sits in a selected item.</summary>
    /// <param name="element">The element to set.</param>
    /// <param name="value"><see langword="true"/> while the item that holds the element is selected.</param>
    public static void SetInSelectedItem(DependencyObject element, bool value)
        => element.SetValue(InSelectedItemProperty, value);

    /// <summary>Gets a value that tells whether text below an element takes the foreground of its nearest control.</summary>
    /// <param name="element">The element to read.</param>
    /// <returns><see langword="true"/> when the text follows the control.</returns>
    public static bool GetInherit(DependencyObject element)
        => (bool)element.GetValue(InheritProperty);

    /// <summary>Sets whether text below an element takes the foreground of its nearest control.</summary>
    /// <param name="element">The element to set.</param>
    /// <param name="value"><see langword="true"/> to make the text follow the control.</param>
    public static void SetInherit(DependencyObject element, bool value)
        => element.SetValue(InheritProperty, value);
}
