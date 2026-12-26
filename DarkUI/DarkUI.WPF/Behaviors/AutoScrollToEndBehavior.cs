using Microsoft.Xaml.Behaviors;
using System;
using System.Collections.Specialized;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Threading;

namespace DarkUI.WPF.Behaviors;

/// <summary>
/// Keeps the end of an output, a log or a build output in sight while new content arrives: a list that gets a new item, a text box that gets text, or a scroll viewer over a collection that
/// <see cref="Source"/> names. It replaces the code behind that listens to the collection of a view model and scrolls.
/// </summary>
/// <remarks>
/// <para>
/// What it watches depends on the element: an <see cref="ItemsControl"/> (a <see cref="ListBox"/>) watches its own items, a <see cref="TextBoxBase"/> its text, and any other element (a
/// <see cref="ScrollViewer"/> around a list) the collection of <see cref="Source"/>. The scroll comes once after a burst of changes, at background priority, when the layout knows the new
/// height. The list is watched through a weak event, so a view that goes away is not kept alive by a collection that outlives it.
/// </para>
/// <para>
/// The behavior scrolls whatever the user does: it is for an output that follows its end. A view that lets the user stop the follow (a pause) does not attach it, or detaches it.
/// </para>
/// </remarks>
public sealed class AutoScrollToEndBehavior : Behavior<FrameworkElement>
{
    /// <summary>Identifies the <see cref="Source"/> dependency property.</summary>
    public static readonly DependencyProperty SourceProperty = DependencyProperty.Register(
        nameof(Source), typeof(INotifyCollectionChanged), typeof(AutoScrollToEndBehavior), new PropertyMetadata(null, OnSourceChanged));

    /// <summary>Identifies the <see cref="IsActive"/> dependency property.</summary>
    public static readonly DependencyProperty IsActiveProperty = DependencyProperty.Register(
        nameof(IsActive), typeof(bool), typeof(AutoScrollToEndBehavior), new PropertyMetadata(true));

    private INotifyCollectionChanged? _watched;
    private bool _scrollPending;

    /// <summary>
    /// Gets or sets a value indicating whether the element follows its end. The default is <see langword="true"/>; a view binds it to the switch of the user (Auto Scroll of an output pane).
    /// </summary>
    public bool IsActive
    {
        get => (bool)GetValue(IsActiveProperty);
        set => SetValue(IsActiveProperty, value);
    }

    /// <summary>
    /// Gets or sets the collection whose new items scroll the element to its end. It is needed for an element that has no items of its own (a scroll viewer); an items control and a text
    /// box follow their own content when it is <see langword="null"/>.
    /// </summary>
    public INotifyCollectionChanged? Source
    {
        get => (INotifyCollectionChanged?)GetValue(SourceProperty);
        set => SetValue(SourceProperty, value);
    }

    /// <inheritdoc/>
    protected override void OnAttached()
    {
        base.OnAttached();

        if (AssociatedObject is TextBoxBase box)
            box.TextChanged += OnTextChanged;

        Watch(Source ?? (AssociatedObject as ItemsControl)?.Items);
    }

    /// <inheritdoc/>
    protected override void OnDetaching()
    {
        if (AssociatedObject is TextBoxBase box)
            box.TextChanged -= OnTextChanged;

        Watch(null);

        base.OnDetaching();
    }

    private static void OnSourceChanged(DependencyObject sender, DependencyPropertyChangedEventArgs e)
    {
        var behavior = (AutoScrollToEndBehavior)sender;

        if (behavior.AssociatedObject is not null)
            behavior.Watch((INotifyCollectionChanged?)e.NewValue ?? (behavior.AssociatedObject as ItemsControl)?.Items);
    }

    private void Watch(INotifyCollectionChanged? collection)
    {
        if (ReferenceEquals(collection, _watched))
            return;

        if (_watched is not null)
            CollectionChangedEventManager.RemoveHandler(_watched, OnCollectionChanged);

        _watched = collection;

        if (_watched is not null)
            CollectionChangedEventManager.AddHandler(_watched, OnCollectionChanged);
    }

    private void OnCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.Action == NotifyCollectionChangedAction.Add)
            Schedule();
    }

    private void OnTextChanged(object sender, TextChangedEventArgs e)
        => Schedule();

    private void Schedule()
    {
        if (_scrollPending || !IsActive || AssociatedObject is null)
            return;

        _scrollPending = true;

        _ = AssociatedObject.Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(ScrollToEnd));
    }

    private void ScrollToEnd()
    {
        _scrollPending = false;

        if (!IsActive)
            return;

        switch (AssociatedObject)
        {
            case null:
                return;
            case TextBoxBase box:
                box.ScrollToEnd();

                return;
            case ListBox { Items.Count: > 0 } list:
                list.ScrollIntoView(list.Items[list.Items.Count - 1]);

                return;
            case ScrollViewer viewer:
                viewer.ScrollToEnd();

                return;
            default:
                FindScrollViewer(AssociatedObject)?.ScrollToEnd();

                return;
        }
    }

    private static ScrollViewer? FindScrollViewer(DependencyObject parent)
    {
        for (int index = 0; index < VisualTreeHelper.GetChildrenCount(parent); index++)
        {
            DependencyObject child = VisualTreeHelper.GetChild(parent, index);

            if ((child as ScrollViewer ?? FindScrollViewer(child)) is { } found)
                return found;
        }

        return null;
    }
}
