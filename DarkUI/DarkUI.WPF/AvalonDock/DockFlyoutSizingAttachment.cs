using AvalonDock;
using AvalonDock.Controls;
using AvalonDock.Layout;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Media;

namespace DarkUI.WPF.AvalonDock;

/// <summary>
/// The rule of <see cref="DockFlyoutSizing.Attach"/> on one docking manager.
/// </summary>
/// <remarks>
/// A pane that leaves its docked place for the side bar announces it with a <c>PropertyChanging</c> of <c>Parent</c> while it still stands in its
/// <see cref="LayoutAnchorablePane"/>; that is the moment the size of the pane is copied into <c>AutoHideWidth</c> and <c>AutoHideHeight</c>.
/// A size that the user dragged on the flyout is stored there by AvalonDock and written with the layout, so it is kept as long as it reaches the minimum.
/// </remarks>
public sealed class DockFlyoutSizingAttachment : IDisposable
{
    private readonly DockingManager _manager;
    private readonly DockFlyoutSizing.Defaults _defaults;
    private readonly Func<LayoutAnchorable, DockFlyoutSizing.Override?>? _overrides;
    private readonly HashSet<LayoutAnchorable> _watched = [];

    private LayoutRoot? _root;
    private bool _isRefreshing;
    private bool _isDisposed;

    internal DockFlyoutSizingAttachment(DockingManager manager, DockFlyoutSizing.Defaults defaults, Func<LayoutAnchorable, DockFlyoutSizing.Override?>? overrides)
    {
        _manager = manager;
        _defaults = defaults;
        _overrides = overrides;

        _manager.LayoutChanged += HandleLayoutChanged;
        Refresh();
    }

    /// <summary>
    /// Applies the minimum and the default to every pane of the layout that stands now.
    /// </summary>
    public void Refresh()
    {
        Follow();

        if (_isDisposed || _isRefreshing || _root is not { } root)
            return;

        _isRefreshing = true;

        try
        {
            LayoutAnchorable[] anchorables = [.. root.Descendents().OfType<LayoutAnchorable>().Concat(root.Hidden).Distinct()];

            foreach (LayoutAnchorable anchorable in anchorables)
            {
                Watch(anchorable);
                Apply(anchorable);
            }

            Forget(anchorables);
        }
        finally
        {
            _isRefreshing = false;
        }
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        if (_isDisposed)
            return;

        _isDisposed = true;
        _manager.LayoutChanged -= HandleLayoutChanged;

        if (_root is not null)
            _root.Updated -= HandleLayoutUpdated;

        foreach (LayoutAnchorable anchorable in _watched)
            anchorable.PropertyChanging -= HandlePropertyChanging;

        _watched.Clear();
    }

    // The layout object is replaced when a layout is restored, so the rule moves to the one that stands now.
    private void Follow()
    {
        if (ReferenceEquals(_root, _manager.Layout))
            return;

        if (_root is not null)
            _root.Updated -= HandleLayoutUpdated;

        _root = _manager.Layout;

        if (_root is not null)
            _root.Updated += HandleLayoutUpdated;
    }

    private void Apply(LayoutAnchorable anchorable)
    {
        DockFlyoutSizing.Override? own = _overrides?.Invoke(anchorable);
        var minimum = new Size(own?.MinimumWidth ?? _defaults.SideMinimum, own?.MinimumHeight ?? _defaults.BottomMinimum);
        var preferred = new Size(own?.PreferredWidth ?? _defaults.SidePreferred, own?.PreferredHeight ?? _defaults.BottomPreferred);

        DockFlyoutSizing.Apply(anchorable, minimum, preferred);
    }

    private void Watch(LayoutAnchorable anchorable)
    {
        if (_watched.Add(anchorable))
            anchorable.PropertyChanging += HandlePropertyChanging;
    }

    private void Forget(LayoutAnchorable[] present)
    {
        foreach (LayoutAnchorable gone in _watched.Where(watched => !present.Contains(watched)).ToArray())
        {
            gone.PropertyChanging -= HandlePropertyChanging;
            _ = _watched.Remove(gone);
        }
    }

    private void HandleLayoutChanged(object? sender, EventArgs e)
        => Refresh();

    private void HandleLayoutUpdated(object? sender, EventArgs e)
        => Refresh();

    private void HandlePropertyChanging(object? sender, System.ComponentModel.PropertyChangingEventArgs e)
    {
        if (e.PropertyName == nameof(LayoutContent.Parent) && sender is LayoutAnchorable { Parent: LayoutAnchorablePane pane } anchorable)
            Capture(anchorable, pane);
    }

    // The pane is about to leave its pane: its flyout opens at the size it has now.
    private void Capture(LayoutAnchorable anchorable, LayoutAnchorablePane pane)
    {
        if (DockedSizeOf(anchorable, pane) is not { } size)
            return;

        if (size.Width > 0.0)
            anchorable.AutoHideWidth = Math.Round(size.Width);

        if (size.Height > 0.0)
            anchorable.AutoHideHeight = Math.Round(size.Height);
    }

    // The control of the pane is the docked size; a pane whose control is not drawn (a layout that was never shown) falls back to its content.
    private Size? DockedSizeOf(LayoutAnchorable anchorable, LayoutAnchorablePane pane)
    {
        if (FindPaneControl(_manager, pane) is { ActualWidth: > 0.0, ActualHeight: > 0.0 } control)
            return new Size(control.ActualWidth, control.ActualHeight);

        return anchorable.Content is FrameworkElement { ActualWidth: > 0.0, ActualHeight: > 0.0 } content ? new Size(content.ActualWidth, content.ActualHeight) : null;
    }

    private static LayoutAnchorablePaneControl? FindPaneControl(DependencyObject parent, LayoutAnchorablePane pane)
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            DependencyObject child = VisualTreeHelper.GetChild(parent, i);

            if (child is LayoutAnchorablePaneControl control && ReferenceEquals(control.Model, pane))
                return control;

            if (FindPaneControl(child, pane) is { } found)
                return found;
        }

        return null;
    }
}
