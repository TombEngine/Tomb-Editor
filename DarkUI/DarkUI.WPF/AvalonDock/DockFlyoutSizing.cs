using AvalonDock.Layout;
using System;
using System.Windows;

namespace DarkUI.WPF.AvalonDock;

/// <summary>
/// Sizes the auto-hide flyout of a dock pane. AvalonDock opens a flyout at <c>AutoHideWidth</c> (or
/// <c>AutoHideHeight</c>), and at the very small <c>AutoHideMinWidth</c> when that is zero, so a pane that
/// was never auto-hidden before opens as a sliver unless the host gives it a useful size.
/// </summary>
public static class DockFlyoutSizing
{
    /// <summary>
    /// Returns the flyout extent to use: the current extent when the user or a saved layout set one (never
    /// below <paramref name="minimum"/>), otherwise the <paramref name="preferred"/> extent (never below
    /// <paramref name="minimum"/>).
    /// </summary>
    /// <param name="current">The extent the anchorable has now; zero or less means none was set.</param>
    /// <param name="minimum">The smallest useful extent of the pane.</param>
    /// <param name="preferred">The extent to open at when none was set.</param>
    public static double Resolve(double current, double minimum, double preferred)
        => Math.Max(current > 0.0 ? current : preferred, minimum);

    /// <summary>
    /// Gives the flyout of <paramref name="anchorable"/> a minimum size, and a starting size when it has none.
    /// A size the user chose by dragging the flyout edge is kept.
    /// </summary>
    /// <param name="anchorable">The pane to size.</param>
    /// <param name="minimum">The smallest useful size of the pane.</param>
    /// <param name="preferred">The size to open at when the anchorable has none yet.</param>
    public static void Apply(LayoutAnchorable anchorable, Size minimum, Size preferred)
    {
        ArgumentNullException.ThrowIfNull(anchorable);

        anchorable.AutoHideMinWidth = minimum.Width;
        anchorable.AutoHideMinHeight = minimum.Height;
        anchorable.AutoHideWidth = Resolve(anchorable.AutoHideWidth, minimum.Width, preferred.Width);
        anchorable.AutoHideHeight = Resolve(anchorable.AutoHideHeight, minimum.Height, preferred.Height);
    }
}
