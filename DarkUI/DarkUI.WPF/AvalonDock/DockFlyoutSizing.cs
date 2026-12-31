using AvalonDock;
using AvalonDock.Layout;
using System;
using System.Windows;

namespace DarkUI.WPF.AvalonDock;

/// <summary>
/// Sizes the auto-hide flyout of the dock panes. AvalonDock opens a flyout at <c>AutoHideWidth</c> (or
/// <c>AutoHideHeight</c>), and at the very small <c>AutoHideMinWidth</c> (100) when that is zero. It never copies the size a
/// pane had while docked into those values, so a pane that is collapsed to the side bar opens as a sliver. <see cref="Attach"/> is the one
/// rule that every host of a <see cref="DockingManager"/> uses: a collapsing pane opens at the size it had while docked, a pane that has no
/// size (restored already hidden, or never docked) opens at a default of its side, and a stored size that is unusable is raised to a minimum.
/// </summary>
public static class DockFlyoutSizing
{
    /// <summary>
    /// The sizes of the one rule: the minimum and the default of a flyout on a side (left or right: the width counts) and on the top or
    /// the bottom (the height counts).
    /// </summary>
    /// <param name="SideMinimum">The smallest width of a side flyout; a stored width below it is raised to it.</param>
    /// <param name="SidePreferred">The width of a side flyout of a pane that has no size.</param>
    /// <param name="BottomMinimum">The smallest height of a bottom or top flyout.</param>
    /// <param name="BottomPreferred">The height of a bottom or top flyout of a pane that has no size.</param>
    public sealed record Defaults(double SideMinimum = 220.0, double SidePreferred = 300.0, double BottomMinimum = 120.0, double BottomPreferred = 220.0)
    {
        /// <summary>Gets the sizes that the studios use.</summary>
        public static Defaults Standard { get; } = new();
    }

    /// <summary>
    /// What one pane asks for in place of the defaults; a value that is <see langword="null"/> leaves the default.
    /// </summary>
    /// <param name="MinimumWidth">The smallest width of the flyout.</param>
    /// <param name="MinimumHeight">The smallest height of the flyout.</param>
    /// <param name="PreferredWidth">The width when the pane has no size.</param>
    /// <param name="PreferredHeight">The height when the pane has no size.</param>
    public sealed record Override(double? MinimumWidth = null, double? MinimumHeight = null, double? PreferredWidth = null, double? PreferredHeight = null);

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
        SetIfChanged(anchorable.AutoHideMinWidth, minimum.Width, value => anchorable.AutoHideMinWidth = value);
        SetIfChanged(anchorable.AutoHideMinHeight, minimum.Height, value => anchorable.AutoHideMinHeight = value);
        SetIfChanged(anchorable.AutoHideWidth, Resolve(anchorable.AutoHideWidth, minimum.Width, preferred.Width), value => anchorable.AutoHideWidth = value);
        SetIfChanged(anchorable.AutoHideHeight, Resolve(anchorable.AutoHideHeight, minimum.Height, preferred.Height), value => anchorable.AutoHideHeight = value);
    }

    /// <summary>
    /// Applies the rule to every pane of a docking manager, now and from then on: to panes that are added later, to a layout that is restored
    /// (the layout object is replaced), and to a pane that is collapsed (it takes the size it has while docked). A size that the user dragged on a flyout is kept across a save
    /// and a restore, until the pane is docked and collapsed again, when its docked size wins. Call it once per manager.
    /// </summary>
    /// <param name="manager">The docking manager.</param>
    /// <param name="defaults">The sizes of the rule, or <see langword="null"/> for <see cref="Defaults.Standard"/>.</param>
    /// <param name="overrides">Gives the sizes that one pane asks for, or <see langword="null"/> to take the defaults for every pane.</param>
    /// <returns>The handle that stops the rule; <see cref="DockFlyoutSizingAttachment.Refresh"/> applies it again when an override changed.</returns>
    public static DockFlyoutSizingAttachment Attach(DockingManager manager, Defaults? defaults = null, Func<LayoutAnchorable, Override?>? overrides = null)
    {
        ArgumentNullException.ThrowIfNull(manager);

        return new DockFlyoutSizingAttachment(manager, defaults ?? Defaults.Standard, overrides);
    }

    private static void SetIfChanged(double current, double value, Action<double> set)
    {
        if (current != value)
            set(value);
    }
}
