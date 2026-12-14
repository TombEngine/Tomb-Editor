using Microsoft.Xaml.Behaviors;
using System;
using System.Windows;

namespace DarkUI.WPF.Behaviors;

/// <summary>
/// Closes the window when its view model asks it to (<see cref="ICloseRequestSource.CloseRequested"/>), so that a view model that finished its work (OK, Cancel) needs no code behind in the window
/// that hands the request on. The view model is the <see cref="FrameworkElement.DataContext"/> of the window; a window that gets another one follows it.
/// </summary>
public sealed class CloseOnRequestBehavior : Behavior<Window>
{
    private ICloseRequestSource? _source;

    /// <inheritdoc/>
    protected override void OnAttached()
    {
        base.OnAttached();

        AssociatedObject.DataContextChanged += OnDataContextChanged;
        AssociatedObject.Closed += OnClosed;

        Watch(AssociatedObject.DataContext as ICloseRequestSource);
    }

    /// <inheritdoc/>
    protected override void OnDetaching()
    {
        AssociatedObject.DataContextChanged -= OnDataContextChanged;
        AssociatedObject.Closed -= OnClosed;

        Watch(null);

        base.OnDetaching();
    }

    private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
        => Watch(e.NewValue as ICloseRequestSource);

    // The view model may outlive the window: it no longer holds on to it.
    private void OnClosed(object? sender, EventArgs e)
        => Watch(null);

    private void OnCloseRequested(object? sender, EventArgs e)
        => AssociatedObject?.Close();

    private void Watch(ICloseRequestSource? source)
    {
        if (ReferenceEquals(source, _source))
            return;

        if (_source is not null)
            _source.CloseRequested -= OnCloseRequested;

        _source = source;

        if (_source is not null)
            _source.CloseRequested += OnCloseRequested;
    }
}
