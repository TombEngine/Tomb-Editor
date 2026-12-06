using System.Windows;
using System.Windows.Controls;

namespace DarkUI.WPF.CustomControls;

/// <summary>
/// The row of buttons at the bottom of a dialog: the items are the buttons, right-aligned and 8 px apart, each at least 80 px wide, and <see cref="LeadingContent"/> sits at the left (a reset button,
/// a status text, "Select all"). The footer has no background of its own and takes only a margin above it. It changes nothing about the buttons: <c>IsDefault</c>, <c>IsCancel</c>, commands and
/// the tab order stay with the dialog.
/// </summary>
public class DialogFooter : ItemsControl
{
    /// <summary>Identifies the <see cref="LeadingContent"/> dependency property.</summary>
    public static readonly DependencyProperty LeadingContentProperty = DependencyProperty.Register(
        nameof(LeadingContent), typeof(object), typeof(DialogFooter), new PropertyMetadata(null));

    static DialogFooter()
        => DefaultStyleKeyProperty.OverrideMetadata(typeof(DialogFooter), new FrameworkPropertyMetadata(typeof(DialogFooter)));

    /// <summary>Gets or sets the content at the left of the footer, such as a reset button or a status text. It is <see langword="null"/> for none.</summary>
    public object? LeadingContent
    {
        get => GetValue(LeadingContentProperty);
        set => SetValue(LeadingContentProperty, value);
    }
}
