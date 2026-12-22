using AvalonDock.Controls;
using AvalonDock.Layout;
using System;
using System.Windows;
using System.Windows.Interop;

namespace DarkUI.WPF.AvalonDock;

/// <summary>
/// Keeps the normal position and size of a maximized floating dock window in the layout, so the window has them again when it is restored after a restart.
/// </summary>
/// <remarks>
/// AvalonDock writes the size that a window has into the layout, also the one it has while it is maximized. The style of the floating windows switches this property on, so every host
/// of the theme has it.
/// </remarks>
public static class FloatingWindowNormalBounds
{
    private const int WmMove = 0x0003;
    private const int WmExitSizeMove = 0x0232;

    private static readonly HwndSourceHook s_hook = HandleMessage;

    /// <summary>Whether the layout keeps the normal bounds of the window while the window is maximized.</summary>
    public static readonly DependencyProperty IsKeptProperty = DependencyProperty.RegisterAttached(
        "IsKept", typeof(bool), typeof(FloatingWindowNormalBounds), new PropertyMetadata(false, OnIsKeptChanged));

    /// <summary>Gets whether the layout keeps the normal bounds of the window while the window is maximized.</summary>
    public static bool GetIsKept(LayoutFloatingWindowControl window)
        => (bool)window.GetValue(IsKeptProperty);

    /// <summary>Sets whether the layout keeps the normal bounds of the window while the window is maximized.</summary>
    public static void SetIsKept(LayoutFloatingWindowControl window, bool value)
        => window.SetValue(IsKeptProperty, value);

    /// <summary>
    /// Writes the bounds of a floating window into every element of its layout that remembers them.
    /// </summary>
    /// <param name="model">The layout of the floating window.</param>
    /// <param name="bounds">The bounds, in units of WPF.</param>
    public static void Store(ILayoutElement model, Rect bounds)
    {
        foreach (ILayoutElement element in model.Descendents())
        {
            switch (element)
            {
                case LayoutAnchorablePaneGroup group: StoreInGroup(group, bounds); break;
                case LayoutAnchorablePane pane: StoreInGroup(pane, bounds); break;
                case LayoutDocumentPaneGroup group: StoreInGroup(group, bounds); break;
                case LayoutDocumentPane pane: StoreInGroup(pane, bounds); break;

                case LayoutContent content:
                    content.FloatingLeft = bounds.Left;
                    content.FloatingTop = bounds.Top;
                    content.FloatingWidth = bounds.Width;
                    content.FloatingHeight = bounds.Height;
                    break;
            }
        }
    }

    private static void StoreInGroup<T>(LayoutPositionableGroup<T> group, Rect bounds)
        where T : class, ILayoutElement
    {
        group.FloatingLeft = bounds.Left;
        group.FloatingTop = bounds.Top;
        group.FloatingWidth = bounds.Width;
        group.FloatingHeight = bounds.Height;
    }

    private static void OnIsKeptChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not LayoutFloatingWindowControl window)
            return;

        window.SizeChanged -= HandleSizeChanged;
        window.StateChanged -= HandleStateChanged;
        window.Loaded -= HandleLoaded;
        RemoveHook(window);

        if (e.NewValue is not true)
            return;

        // The handlers of AvalonDock are added in the constructor of the window, so these run after them.
        window.SizeChanged += HandleSizeChanged;
        window.StateChanged += HandleStateChanged;
        window.Loaded += HandleLoaded;

        if (window.IsLoaded)
            AddHook(window);
    }

    private static void HandleSizeChanged(object sender, SizeChangedEventArgs e)
        => KeepNormalBounds((LayoutFloatingWindowControl)sender);

    private static void HandleStateChanged(object? sender, EventArgs e)
    {
        if (sender is LayoutFloatingWindowControl window)
            KeepNormalBounds(window);
    }

    private static void HandleLoaded(object sender, RoutedEventArgs e)
    {
        var window = (LayoutFloatingWindowControl)sender;

        RemoveHook(window);
        AddHook(window);
    }

    private static void AddHook(Window window)
        => (PresentationSource.FromVisual(window) as HwndSource)?.AddHook(s_hook);

    private static void RemoveHook(Window window)
        => (PresentationSource.FromVisual(window) as HwndSource)?.RemoveHook(s_hook);

    // A drag to the top edge of the screen maximizes the window before the drag ends, and AvalonDock writes the size again at the end of the drag, after this hook. A maximized window
    // that a shortcut of the system moves to a monitor of the same size and scale changes neither its state nor its size, so only the move tells of its new normal position.
    private static nint HandleMessage(nint handle, int message, nint wParam, nint lParam, ref bool handled)
    {
        if (message is WmExitSizeMove or WmMove && HwndSource.FromHwnd(handle)?.RootVisual is LayoutFloatingWindowControl { WindowState: WindowState.Maximized } window)
            window.Dispatcher.BeginInvoke(() => KeepNormalBounds(window));

        return 0;
    }

    private static void KeepNormalBounds(LayoutFloatingWindowControl window)
    {
        if (window.WindowState != WindowState.Maximized)
            return;

        Rect bounds = window.RestoreBounds;

        // A window without a handle has no bounds.
        if (!bounds.IsEmpty)
            Store(window.Model, bounds);
    }
}
