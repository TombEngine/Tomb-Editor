using AvalonDock.Layout;
using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace DarkUI.WPF.AvalonDock;

/// <summary>
/// The sizes of one element of a dock layout (a pane, or a group of panes) along one axis. AvalonDock keeps the interface that all its elements share for this internal, so each kind of
/// element is reached through its base class.
/// </summary>
internal abstract class DockElement
{
    /// <summary>Gets the elements of a group that take part in the layout.</summary>
    /// <param name="group">A <see cref="LayoutPanel"/> or a group of panes.</param>
    public static DockElement[] ChildrenOf(ILayoutContainer group)
        => [.. group.Children.Select(Create).OfType<DockElement>()];

    /// <summary>Gets the element of the layout.</summary>
    public abstract ILayoutElement Model { get; }

    /// <summary>Gets a value that tells whether the element is shown (a pane with no panels is not).</summary>
    public abstract bool IsVisible { get; }

    /// <summary>Gets the length that the user or the layout gave the element.</summary>
    /// <param name="orientation">The axis.</param>
    public abstract GridLength GetLength(Orientation orientation);

    /// <summary>Sets the length of the element, as a splitter does.</summary>
    /// <param name="orientation">The axis.</param>
    /// <param name="length">The length.</param>
    public abstract void SetLength(Orientation orientation, GridLength length);

    /// <summary>Gets the length of an element with a length in pixels before the lack of space shrank it.</summary>
    /// <param name="orientation">The axis.</param>
    public abstract double GetWantedPixels(Orientation orientation);

    /// <summary>Shows an element with a length in pixels smaller than it wants to be; the wanted length stays.</summary>
    /// <param name="orientation">The axis.</param>
    /// <param name="pixels">The length to show, or the wanted length to show it whole.</param>
    public abstract void Shrink(Orientation orientation, double pixels);

    /// <summary>Sets the smallest length of the element, which is where a splitter stops.</summary>
    /// <param name="orientation">The axis.</param>
    /// <param name="minimum">The smallest length.</param>
    public abstract void SetMinimum(Orientation orientation, double minimum);

    private static DockElement? Create(ILayoutElement model)
        => model switch
        {
            LayoutPanel panel => new Element<ILayoutPanelElement>(panel),
            LayoutAnchorablePaneGroup group => new Element<ILayoutAnchorablePane>(group),
            LayoutAnchorablePane pane => new Element<LayoutAnchorable>(pane),
            LayoutDocumentPaneGroup group => new Element<ILayoutDocumentPane>(group),
            LayoutDocumentPane pane => new Element<LayoutContent>(pane),
            _ => null
        };

    private sealed class Element<T>(LayoutPositionableGroup<T> group) : DockElement
        where T : class, ILayoutElement
    {
        public override ILayoutElement Model => group;

        public override bool IsVisible => group.IsVisible;

        public override GridLength GetLength(Orientation orientation)
            => orientation == Orientation.Horizontal ? group.DockWidth : group.DockHeight;

        public override void SetLength(Orientation orientation, GridLength length)
        {
            if (orientation == Orientation.Horizontal)
                group.DockWidth = length;
            else
                group.DockHeight = length;
        }

        public override double GetWantedPixels(Orientation orientation)
            => orientation == Orientation.Horizontal ? group.FixedDockWidth : group.FixedDockHeight;

        public override void Shrink(Orientation orientation, double pixels)
        {
            // AvalonDock ignores a value that equals the wanted length, and takes any larger one as the wanted length.
            double value = pixels >= GetWantedPixels(orientation) ? pixels + 1.0 : pixels;

            if (orientation == Orientation.Horizontal)
                group.ResizableAbsoluteDockWidth = value;
            else
                group.ResizableAbsoluteDockHeight = value;
        }

        public override void SetMinimum(Orientation orientation, double minimum)
        {
            double value = Math.Max(minimum, 0.0);

            if (orientation == Orientation.Horizontal)
                group.DockMinWidth = value;
            else
                group.DockMinHeight = value;
        }
    }
}
