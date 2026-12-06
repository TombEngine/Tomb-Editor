using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace DarkUI.WPF.Extensions;

/// <summary>
/// Makes a closed combo box step through its items with the mouse wheel while the pointer is over it, without the control having the focus or being opened first, as the combo box
/// of WinForms did. A closed, enabled combo box moves <see cref="Selector.SelectedIndex"/> by one item per notch, stops at the first and the last item, and takes the wheel itself, even inside
/// a scrolling panel; an open drop-down list scrolls as usual. The implicit styles of <see cref="ComboBox"/> and <c>SearchableComboBox</c> turn it on; a combo box that must not react sets
/// the property to <see langword="false"/>.
/// </summary>
public static class ComboBoxWheel
{
    /// <summary>Identifies the <c>IsEnabled</c> attached property. The default is <see langword="false"/>; the DarkUI styles of the combo boxes set it to <see langword="true"/>.</summary>
    public static readonly DependencyProperty IsEnabledProperty = DependencyProperty.RegisterAttached(
        "IsEnabled",
        typeof(bool),
        typeof(ComboBoxWheel),
        new PropertyMetadata(false, OnIsEnabledChanged));

    /// <summary>Gets whether a combo box steps through its items with the mouse wheel.</summary>
    /// <param name="element">The element to read.</param>
    /// <returns><see langword="true"/> when the wheel changes the selection of a closed combo box.</returns>
    public static bool GetIsEnabled(DependencyObject element)
    {
        ArgumentNullException.ThrowIfNull(element);

        return (bool)element.GetValue(IsEnabledProperty);
    }

    /// <summary>Sets whether a combo box steps through its items with the mouse wheel.</summary>
    /// <param name="element">The element to set.</param>
    /// <param name="value"><see langword="true"/> to let the wheel change the selection of a closed combo box.</param>
    public static void SetIsEnabled(DependencyObject element, bool value)
    {
        ArgumentNullException.ThrowIfNull(element);

        element.SetValue(IsEnabledProperty, value);
    }

    private static void OnIsEnabledChanged(DependencyObject sender, DependencyPropertyChangedEventArgs e)
    {
        if (sender is not ComboBox comboBox)
            return;

        // Unhooking first keeps a second change to true from hooking the handler twice.
        comboBox.PreviewMouseWheel -= OnPreviewMouseWheel;

        if ((bool)e.NewValue)
            comboBox.PreviewMouseWheel += OnPreviewMouseWheel;
    }

    private static void OnPreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (e.Handled || sender is not ComboBox comboBox)
            return;

        if (comboBox.IsDropDownOpen || !comboBox.IsEnabled || comboBox.Items.Count == 0)
            return;

        // The wheel over the open drop-down list belongs to the list.
        if (e.OriginalSource is DependencyObject source && source != comboBox && !comboBox.IsAncestorOf(source))
            return;

        int index = Math.Clamp(comboBox.SelectedIndex + (e.Delta > 0 ? -1 : 1), 0, comboBox.Items.Count - 1);

        if (index != comboBox.SelectedIndex)
            comboBox.SelectedIndex = index;

        e.Handled = true;
    }
}
