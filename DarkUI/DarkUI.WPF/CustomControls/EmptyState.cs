using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;

namespace DarkUI.WPF.CustomControls;

/// <summary>
/// What a list, a pane or a page shows where it has nothing to show: an optional icon, a message in the muted text colour, and an optional action under the message (a link button).
/// The control is centred in its parent; a caller sets <see cref="FrameworkElement.VerticalAlignment"/> to <see cref="VerticalAlignment.Top"/> for a list that grows. It never decides
/// when it is shown: the caller binds <see cref="UIElement.Visibility"/>.
/// </summary>
/// <remarks>
/// DarkUI ships no English text, so the caller gives the message. <see cref="ContentControl.Content"/> is the optional action under the message.
/// </remarks>
public class EmptyState : ContentControl
{
    /// <summary>Identifies the <see cref="Message"/> dependency property.</summary>
    public static readonly DependencyProperty MessageProperty = DependencyProperty.Register(
        nameof(Message), typeof(string), typeof(EmptyState), new PropertyMetadata(null));

    /// <summary>Identifies the <see cref="Icon"/> dependency property.</summary>
    public static readonly DependencyProperty IconProperty = DependencyProperty.Register(
        nameof(Icon), typeof(object), typeof(EmptyState), new PropertyMetadata(null));

    static EmptyState()
        => DefaultStyleKeyProperty.OverrideMetadata(typeof(EmptyState), new FrameworkPropertyMetadata(typeof(EmptyState)));

    /// <summary>Gets or sets the message, wrapped and centred in the muted text colour. It is <see langword="null"/> for no message.</summary>
    public string? Message
    {
        get => (string?)GetValue(MessageProperty);
        set => SetValue(MessageProperty, value);
    }

    /// <summary>
    /// Gets or sets the icon above the message, 24 px: an <see cref="System.Windows.Media.ImageSource"/>, a <see cref="System.Windows.Media.Geometry"/> drawn in the glyph colour, or
    /// any element. It is <see langword="null"/> for no icon.
    /// </summary>
    public object? Icon
    {
        get => GetValue(IconProperty);
        set => SetValue(IconProperty, value);
    }

    /// <inheritdoc/>
    protected override AutomationPeer OnCreateAutomationPeer()
        => new EmptyStateAutomationPeer(this);

    private sealed class EmptyStateAutomationPeer(EmptyState owner) : FrameworkElementAutomationPeer(owner)
    {
        protected override string GetClassNameCore()
            => nameof(EmptyState);

        protected override AutomationControlType GetAutomationControlTypeCore()
            => AutomationControlType.Group;

        // The name is the message; the base name of a content control is the text of its content, which is the action.
        protected override string GetNameCore()
        {
            string name = AutomationProperties.GetName(owner);

            return string.IsNullOrEmpty(name) ? owner.Message ?? string.Empty : name;
        }
    }
}
