using Microsoft.Xaml.Behaviors;
using System;
using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Threading;

namespace DarkUI.WPF.Behaviors;

/// <summary>
/// Puts the keyboard focus in the element once it is loaded, and selects the text of a text box, so that typing replaces it (the name box of a form or a dialog). It replaces a
/// <c>Loaded</c> handler in the code behind that calls <c>Focus()</c> and <c>SelectAll()</c>.
/// </summary>
/// <remarks>
/// The focus is set from the dispatcher, at <see cref="Priority"/>, after the layout of the page that loaded the element: a page that is shown again (a tab that comes back) takes the focus
/// again, as the handler did. An element that is disabled or not visible by then takes no focus.
/// </remarks>
public sealed class FocusOnLoadBehavior : Behavior<FrameworkElement>
{
    /// <summary>Identifies the <see cref="SelectAll"/> dependency property.</summary>
    public static readonly DependencyProperty SelectAllProperty = DependencyProperty.Register(
        nameof(SelectAll), typeof(bool), typeof(FocusOnLoadBehavior), new PropertyMetadata(true));

    /// <summary>Gets or sets a value indicating whether the text of a text box is selected with the focus. The default is <see langword="true"/>; an element that is no text box ignores it.</summary>
    public bool SelectAll
    {
        get => (bool)GetValue(SelectAllProperty);
        set => SetValue(SelectAllProperty, value);
    }

    /// <summary>Gets or sets the priority at which the focus is set. The default is <see cref="DispatcherPriority.Input"/>, after the layout and the rendering of the page.</summary>
    public DispatcherPriority Priority { get; set; } = DispatcherPriority.Input;

    /// <inheritdoc/>
    protected override void OnAttached()
    {
        base.OnAttached();

        AssociatedObject.Loaded += OnLoaded;

        // A behavior that is attached to an element that is in a window already (in code) has missed the event.
        if (AssociatedObject.IsLoaded)
            Schedule();
    }

    /// <inheritdoc/>
    protected override void OnDetaching()
    {
        AssociatedObject.Loaded -= OnLoaded;

        base.OnDetaching();
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
        => Schedule();

    private void Schedule()
        => _ = AssociatedObject.Dispatcher.BeginInvoke(Priority, new Action(Apply));

    private void Apply()
    {
        // The behavior may have been detached meanwhile.
        if (AssociatedObject is not { IsEnabled: true, IsVisible: true } element)
            return;

        _ = element.Focus();

        if (SelectAll && element is TextBoxBase box)
            box.SelectAll();
    }
}
