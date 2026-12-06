using System.Collections;
using System.Windows;
using System.Windows.Controls;

namespace DarkUI.WPF.CustomControls;

/// <summary>
/// The row of buttons at the bottom of a dialog: the items are the buttons, right-aligned and 8 px apart, each at least 80 px wide, and <see cref="LeadingContent"/> sits at the left (a reset button,
/// a status text, "Select all"). The footer has no background of its own and takes only a margin above it. It changes nothing about the buttons: <c>IsDefault</c>, <c>IsCancel</c>, commands and
/// the tab order stay with the dialog.
/// </summary>
/// <remarks>
/// The implicit <see cref="Button"/> style of the footer (the DarkUI button with the 80 px minimum width) is closer to its buttons than any implicit button style that the dialog defines, so it
/// replaces that style for the buttons of the items and for the buttons of <see cref="LeadingContent"/>. The leading content is a logical child of the footer, so it inherits the
/// <see cref="FrameworkElement.DataContext"/> of the dialog even before the template is applied.
/// </remarks>
public class DialogFooter : ItemsControl
{
    /// <summary>Identifies the <see cref="LeadingContent"/> dependency property.</summary>
    public static readonly DependencyProperty LeadingContentProperty = DependencyProperty.Register(
        nameof(LeadingContent), typeof(object), typeof(DialogFooter), new PropertyMetadata(null, OnLeadingContentChanged));

    static DialogFooter()
        => DefaultStyleKeyProperty.OverrideMetadata(typeof(DialogFooter), new FrameworkPropertyMetadata(typeof(DialogFooter)));

    /// <summary>Gets or sets the content at the left of the footer, such as a reset button or a status text. It is <see langword="null"/> for none.</summary>
    public object? LeadingContent
    {
        get => GetValue(LeadingContentProperty);
        set => SetValue(LeadingContentProperty, value);
    }

    /// <inheritdoc/>
    protected override IEnumerator LogicalChildren
    {
        get
        {
            IEnumerator items = base.LogicalChildren;

            return LeadingContent is null ? items : EnumerateWithLeadingContent(items);
        }
    }

    private static void OnLeadingContentChanged(DependencyObject sender, DependencyPropertyChangedEventArgs e)
    {
        var footer = (DialogFooter)sender;

        if (e.OldValue is not null)
            footer.RemoveLogicalChild(e.OldValue);

        if (e.NewValue is not null)
            footer.AddLogicalChild(e.NewValue);
    }

    private IEnumerator EnumerateWithLeadingContent(IEnumerator items)
    {
        object? leading = LeadingContent;

        if (leading is not null)
            yield return leading;

        while (items.MoveNext())
            yield return items.Current;
    }
}
