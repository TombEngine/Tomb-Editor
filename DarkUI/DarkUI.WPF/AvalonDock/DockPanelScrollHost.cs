using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace DarkUI.WPF.AvalonDock;

/// <summary>
/// Holds the view of a dock panel, and scrolls it when the panel is smaller than the size that the view states as its smallest one (<see cref="FrameworkElement.MinWidth"/> and
/// <see cref="FrameworkElement.MinHeight"/>), so that every control can be reached at any size. The scroll bars show only then.
/// </summary>
/// <remarks>
/// A view always gets a limited size: the size of the panel, or its own smallest size when that is larger. So a list, a tree or a drawing area in it keeps its own scrolling, its
/// virtualization and its wheel. The bars follow from the two sizes alone and not from a first try without them, as with <see cref="ScrollBarVisibility.Auto"/>, so they
/// cannot switch each other on and off. While nothing scrolls the host changes nothing: neither the wheel nor a key stops at it.
/// </remarks>
public class DockPanelScrollHost : ScrollViewer
{
    // The layout rounds sizes to whole pixels of the screen; a view that lacks less than one is whole.
    private const double Tolerance = 1.0;

    /// <summary>Identifies the <see cref="View"/> dependency property.</summary>
    public static readonly DependencyProperty ViewProperty = DependencyProperty.Register(
        nameof(View), typeof(object), typeof(DockPanelScrollHost), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsMeasure));

    static DockPanelScrollHost()
    {
        FocusableProperty.OverrideMetadata(typeof(DockPanelScrollHost), new FrameworkPropertyMetadata(false));
        IsTabStopProperty.OverrideMetadata(typeof(DockPanelScrollHost), new FrameworkPropertyMetadata(false));
        HorizontalScrollBarVisibilityProperty.OverrideMetadata(typeof(DockPanelScrollHost), new FrameworkPropertyMetadata(ScrollBarVisibility.Disabled));
        VerticalScrollBarVisibilityProperty.OverrideMetadata(typeof(DockPanelScrollHost), new FrameworkPropertyMetadata(ScrollBarVisibility.Disabled));
    }

    /// <summary>Gets or sets the view that states the smallest size, the content of the panel.</summary>
    public object? View
    {
        get => GetValue(ViewProperty);
        set => SetValue(ViewProperty, value);
    }

    /// <inheritdoc/>
    protected override Size MeasureOverride(Size constraint)
    {
        Size minimum = DockMinimumSizes.GetViewMinimum(View);
        bool scrollsDown = minimum.Height - constraint.Height > Tolerance;
        bool scrollsAcross = minimum.Width - constraint.Width + (scrollsDown ? Defaults.ScrollBar_Width : 0.0) > Tolerance;

        // A horizontal bar takes height, which can need the vertical one in turn.
        if (scrollsAcross && !scrollsDown && minimum.Height - constraint.Height + Defaults.ScrollBar_Height > Tolerance)
            scrollsDown = true;

        VerticalScrollBarVisibility = scrollsDown ? ScrollBarVisibility.Visible : ScrollBarVisibility.Disabled;
        HorizontalScrollBarVisibility = scrollsAcross ? ScrollBarVisibility.Visible : ScrollBarVisibility.Disabled;

        if (Content is FrameworkElement content)
        {
            content.Height = scrollsDown ? minimum.Height : double.NaN;
            content.Width = scrollsAcross ? minimum.Width : double.NaN;
        }

        return base.MeasureOverride(constraint);
    }

    /// <inheritdoc/>
    protected override void OnMouseWheel(MouseWheelEventArgs e)
    {
        // The base class takes the wheel even when there is nothing to scroll.
        if (VerticalScrollBarVisibility == ScrollBarVisibility.Visible)
            base.OnMouseWheel(e);
    }

    /// <inheritdoc/>
    protected override void OnKeyDown(KeyEventArgs e)
    {
        // The base class would take the arrow and page keys from the shortcuts of the window. The focus scrolls the control that has it into view without them.
    }
}
