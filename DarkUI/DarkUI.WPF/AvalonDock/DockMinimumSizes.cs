using AvalonDock;
using AvalonDock.Layout;
using System;
using System.Linq;
using System.Windows;

namespace DarkUI.WPF.AvalonDock;

/// <summary>
/// The smallest sizes of the dock panels, in one place for every host of a <see cref="DockingManager"/>. A view states its smallest usable size once, as its
/// own <see cref="FrameworkElement.MinWidth"/> and <see cref="FrameworkElement.MinHeight"/>, and <see cref="Attach"/> holds it wherever the panel goes: docked on any
/// side, as one of the tabs of a pane, in a floating window, and after a layout was restored or reset.
/// </summary>
/// <remarks>
/// When the minimums of a row or a column of panes do not fit the space there is (a small window), the panes shrink below them together, and each panel
/// scrolls: <see cref="DockPanelScrollHost"/> is part of the template of a panel.
/// </remarks>
public static class DockMinimumSizes
{
    /// <summary>The height of the caption above a docked panel.</summary>
    public const double CaptionHeight = 25.0;

    /// <summary>The height of the tab strip of a pane that holds more than one panel.</summary>
    public const double TabStripHeight = 22.0;

    // What a pane keeps when even the smallest sizes do not fit: a strip of the panel that shows a control and the parts of its scroll bar.
    internal static readonly Size Floor = new(100.0, CaptionHeight + 50.0);

    // A document is a drawing area or a text, which states no size of its own; this shows a useful part of it.
    private static readonly Size s_document = new(200.0, 150.0 + CaptionHeight);

    /// <summary>Holds the smallest sizes of the panels of a docking manager, now and from then on. Call it once per manager.</summary>
    /// <param name="manager">The docking manager.</param>
    /// <returns>The handle that stops the rule.</returns>
    public static IDisposable Attach(DockingManager manager)
    {
        ArgumentNullException.ThrowIfNull(manager);

        return new DockMinimumSizesAttachment(manager);
    }

    /// <summary>Gets the smallest usable size of a panel: the one that its view states, with the caption of the panel.</summary>
    /// <param name="content">The panel.</param>
    /// <returns>The size; an axis on which the view states nothing has the size that shows a strip of the panel.</returns>
    public static Size GetPanelMinimum(LayoutContent content)
    {
        ArgumentNullException.ThrowIfNull(content);

        Size view = GetViewMinimum(content.Content);
        Size least = content is LayoutDocument ? s_document : Floor;

        return new Size(view.Width > 0.0 ? view.Width : least.Width, view.Height > 0.0 ? view.Height + CaptionHeight : least.Height);
    }

    /// <summary>Gets the smallest size of the flyout of a panel that is collapsed to the side bar, for <see cref="DockFlyoutSizing.Attach"/>.</summary>
    /// <param name="anchorable">The panel.</param>
    /// <param name="defaults">The sizes of the rule for the flyouts; no flyout becomes smaller than its minimums. The standard sizes when it is <see langword="null"/>.</param>
    /// <returns>The minimums of the flyout.</returns>
    public static DockFlyoutSizing.Override GetFlyoutMinimum(LayoutAnchorable anchorable, DockFlyoutSizing.Defaults? defaults = null)
    {
        defaults ??= DockFlyoutSizing.Defaults.Standard;

        Size panel = GetPanelMinimum(anchorable);

        return new DockFlyoutSizing.Override(MinimumWidth: Math.Max(panel.Width, defaults.SideMinimum), MinimumHeight: Math.Max(panel.Height, defaults.BottomMinimum));
    }

    /// <summary>Gets the size that a view states as its smallest one, with its margin.</summary>
    /// <param name="view">The view, the content of a panel.</param>
    /// <returns>The size; zero on an axis on which the view states nothing.</returns>
    internal static Size GetViewMinimum(object? view)
        => view is FrameworkElement element
            ? new Size(
                element.MinWidth > 0.0 ? element.MinWidth + element.Margin.Left + element.Margin.Right : 0.0,
                element.MinHeight > 0.0 ? element.MinHeight + element.Margin.Top + element.Margin.Bottom : 0.0)
            : default;

    // The tabs of a pane share its size, so the pane needs the largest of them.
    internal static Size GetPaneMinimum(ILayoutContainer pane)
    {
        Size[] panels = [.. pane.Children.OfType<LayoutContent>().Select(GetPanelMinimum)];

        if (panels.Length == 0)
            return Floor;

        double height = panels.Max(static panel => panel.Height);

        // A pane that is alone in a floating window has no caption (the window shows it), and neither has a document pane without its tabs.
        if (pane is LayoutAnchorablePane { IsDirectlyHostedInFloatingWindow: true } or LayoutDocumentPane { ShowHeader: false })
            height -= CaptionHeight;

        return new Size(panels.Max(static panel => panel.Width), height + (pane is LayoutAnchorablePane && panels.Length > 1 ? TabStripHeight : 0.0));
    }
}
