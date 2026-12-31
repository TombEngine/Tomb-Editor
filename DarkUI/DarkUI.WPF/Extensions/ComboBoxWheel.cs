using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace DarkUI.WPF.Extensions;

/// <summary>
/// Makes a closed combo box step through its items with the mouse wheel. A closed, enabled combo box moves <see cref="Selector.SelectedIndex"/> by one item per notch, stops at the first and the
/// last item, and takes the wheel itself, even inside a scrolling panel; an open drop-down list scrolls as usual. By default only a combo box that has the keyboard focus reacts, so the wheel over an
/// unfocused one scrolls the page behind it; <see cref="WheelBehavior.RequireFocus"/> (app-wide) or <see cref="RequireFocusProperty"/> (per combo box) lets the wheel act on hover instead, as the
/// combo box of WinForms did. The implicit styles of <see cref="ComboBox"/> and <c>SearchableComboBox</c> turn the behavior on; a combo box that must not react sets
/// <see cref="IsEnabledProperty"/> to <see langword="false"/>.
/// </summary>
public static class ComboBoxWheel
{
    /// <summary>Identifies the <c>IsEnabled</c> attached property. The default is <see langword="false"/>; the DarkUI styles of the combo boxes set it to <see langword="true"/>.</summary>
    public static readonly DependencyProperty IsEnabledProperty = DependencyProperty.RegisterAttached(
        "IsEnabled",
        typeof(bool),
        typeof(ComboBoxWheel),
        new PropertyMetadata(false, OnIsEnabledChanged));

    /// <summary>
    /// Identifies the <c>RequireFocus</c> attached property: whether the wheel changes the selection only while the combo box has the keyboard focus. The default is <see langword="null"/>, which
    /// follows <see cref="WheelBehavior.RequireFocus"/>; a value that is set wins.
    /// </summary>
    public static readonly DependencyProperty RequireFocusProperty = DependencyProperty.RegisterAttached(
        "RequireFocus",
        typeof(bool?),
        typeof(ComboBoxWheel),
        new PropertyMetadata(null));

    // The collector of a combo box that the wheel has turned over.
    private static readonly DependencyProperty s_stepsProperty = DependencyProperty.RegisterAttached("Steps", typeof(WheelStepCollector), typeof(ComboBoxWheel));

    /// <summary>Gets whether a combo box steps through its items with the mouse wheel.</summary>
    /// <param name="element">The element to read.</param>
    /// <returns><see langword="true"/> when the wheel changes the selection of a closed combo box.</returns>
    public static bool GetIsEnabled(DependencyObject element)
        => (bool)element.GetValue(IsEnabledProperty);

    /// <summary>Sets whether a combo box steps through its items with the mouse wheel.</summary>
    /// <param name="element">The element to set.</param>
    /// <param name="value"><see langword="true"/> to let the wheel change the selection of a closed combo box.</param>
    public static void SetIsEnabled(DependencyObject element, bool value)
        => element.SetValue(IsEnabledProperty, value);

    /// <summary>Gets whether the wheel changes the selection only while the combo box has the keyboard focus.</summary>
    /// <param name="element">The element to read.</param>
    /// <returns>The value that is set on the element, or <see langword="null"/> when the element follows <see cref="WheelBehavior.RequireFocus"/>.</returns>
    public static bool? GetRequireFocus(DependencyObject element)
        => (bool?)element.GetValue(RequireFocusProperty);

    /// <summary>Sets whether the wheel changes the selection only while the combo box has the keyboard focus.</summary>
    /// <param name="element">The element to set.</param>
    /// <param name="value"><see langword="true"/> to require the focus, <see langword="false"/> to react on hover, <see langword="null"/> to follow <see cref="WheelBehavior.RequireFocus"/>.</param>
    public static void SetRequireFocus(DependencyObject element, bool? value)
        => element.SetValue(RequireFocusProperty, value);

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

        // The wheel over the open drop-down list belongs to the list, so a wheel that is still here comes from inside the closed combo box.
        if (comboBox.IsDropDownOpen || !comboBox.IsEnabled || comboBox.Items.Count == 0)
            return;

        if ((GetRequireFocus(comboBox) ?? WheelBehavior.RequireFocus) && !comboBox.IsKeyboardFocusWithin)
            return;

        if (comboBox.GetValue(s_stepsProperty) is not WheelStepCollector steps)
            comboBox.SetValue(s_stepsProperty, steps = new WheelStepCollector());

        if (steps.Collect(e.Delta) is int step and not 0)
        {
            int index = Math.Clamp(comboBox.SelectedIndex - step, 0, comboBox.Items.Count - 1);

            if (index != comboBox.SelectedIndex)
                comboBox.SelectedIndex = index;
        }

        e.Handled = true;
    }
}
