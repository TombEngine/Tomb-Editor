using System;
using System.Windows;

namespace DarkUI.WPF;

/// <summary>
/// The attached property that makes a control report a state: an input with a validation message, a row of a failed operation, a button that
/// resets something. The templates of <c>TextBox</c>, <c>NumericUpDown</c>, <c>ComboBox</c>, <c>SearchableComboBox</c>, <c>AutoCompleteBox</c>,
/// <c>Button</c>, <c>DataGridRow</c> and <c>ListBoxItem</c> read it and draw the <c>Brush_Status_*</c> brushes of the severity: inputs and buttons
/// change their background and their frame (the frame wins over the keyboard focus border), rows change their background (a selected row keeps
/// its selection colour).
/// </summary>
/// <remarks>
/// A failed validation of the text, the selected item or the value of an input sets the severity to <see cref="StatusSeverity.Error"/> with a style
/// trigger. A style value is weaker than a local value, so an input whose <c>Status.Severity</c> is set locally (a binding included) hides its validation
/// error: set the severity from the view model, or leave it unset on a validated input. The flat button styles (<c>ButtonFlat</c>,
/// <c>ToggleButtonFlat</c>) and the buttons of a tool bar draw no status; only the default button style does.
/// </remarks>
public static class Status
{
    /// <summary>Identifies the <c>Severity</c> attached property. The default is <see cref="StatusSeverity.None"/>, and it is not inherited.</summary>
    public static readonly DependencyProperty SeverityProperty = DependencyProperty.RegisterAttached(
        "Severity",
        typeof(StatusSeverity),
        typeof(Status),
        new FrameworkPropertyMetadata(StatusSeverity.None));

    /// <summary>Gets how an element reports its state.</summary>
    /// <param name="element">The element to read.</param>
    /// <returns>The severity; <see cref="StatusSeverity.None"/> when the element reports nothing.</returns>
    public static StatusSeverity GetSeverity(DependencyObject element)
    {
        ArgumentNullException.ThrowIfNull(element);

        return (StatusSeverity)element.GetValue(SeverityProperty);
    }

    /// <summary>Sets how an element reports its state.</summary>
    /// <param name="element">The element to set.</param>
    /// <param name="value">The severity.</param>
    public static void SetSeverity(DependencyObject element, StatusSeverity value)
    {
        ArgumentNullException.ThrowIfNull(element);

        element.SetValue(SeverityProperty, value);
    }
}
