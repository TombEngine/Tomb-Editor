using AvalonDock;
using AvalonDock.Controls;
using AvalonDock.Layout;
using System;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

namespace DarkUI.WPF.AvalonDock;

/// <summary>
/// The rule of <see cref="DockMinimumSizes.Attach"/> on one docking manager.
/// </summary>
/// <remarks>
/// AvalonDock reads the minimum of a pane only while it builds the rows and columns of a group, so a minimum that is set later has no effect. The rule
/// therefore writes the rows and columns itself, after a layout pass and from the outer group to the inner ones, as a function of nothing but the
/// stated sizes, the lengths of the layout and the space there is. The same space gives the same sizes, so the layout settles in one more pass, before the window is drawn.
/// </remarks>
internal sealed class DockMinimumSizesAttachment : IDisposable
{
    // Lengths that differ by less than this are the same after the rounding of the layout.
    private const double Tolerance = 0.5;

    // The control of each group of panes. A floating window holds its groups outside of its visual tree, so the groups are met when they get a size.
    private static readonly ConditionalWeakTable<ILayoutElement, Grid> s_groups = new();

    private static readonly ConditionalWeakTable<DockingManager, DockMinimumSizesAttachment> s_attached = new();

    private readonly DockingManager _manager;

    private bool _isApplying;

    static DockMinimumSizesAttachment()
    {
        var sized = new SizeChangedEventHandler(HandleGroupSizeChanged);

        EventManager.RegisterClassHandler(typeof(LayoutPanelControl), FrameworkElement.SizeChangedEvent, sized);
        EventManager.RegisterClassHandler(typeof(LayoutAnchorablePaneGroupControl), FrameworkElement.SizeChangedEvent, sized);
        EventManager.RegisterClassHandler(typeof(LayoutDocumentPaneGroupControl), FrameworkElement.SizeChangedEvent, sized);
        EventManager.RegisterClassHandler(typeof(LayoutGridResizerControl), Thumb.DragCompletedEvent, new DragCompletedEventHandler(HandleSplitterReleased));
    }

    internal DockMinimumSizesAttachment(DockingManager manager)
    {
        _manager = manager;
        _manager.LayoutUpdated += HandleLayoutUpdated;
        s_attached.AddOrUpdate(manager, this);
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _manager.LayoutUpdated -= HandleLayoutUpdated;
        _ = s_attached.Remove(_manager);
    }

    private static void HandleGroupSizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (sender is Grid grid and ILayoutControl { Model: { } model })
            s_groups.AddOrUpdate(model, grid);
    }

    // AvalonDock moves a splitter by adding the distance to the lengths of the layout. Those differ from the lengths on the screen as soon as a minimum
    // or a lack of space changed one, and the splitter would seem stuck. So the lengths on the screen become the ones of the layout first.
    private static void HandleSplitterReleased(object sender, DragCompletedEventArgs e)
    {
        if (sender is not LayoutGridResizerControl { Parent: Grid grid } || grid is not ILayoutControl { Model: ILayoutOrientableGroup group })
            return;

        if (group.Root?.Manager is not { } manager || !s_attached.TryGetValue(manager, out _))
            return;

        foreach (DockElement child in DockElement.ChildrenOf(group))
        {
            if (!child.IsVisible || FindControl(grid, child.Model) is not { } control)
                continue;

            double actual = group.Orientation == Orientation.Horizontal ? control.ActualWidth : control.ActualHeight;

            if (actual > 0.0)
                child.SetLength(group.Orientation, new GridLength(actual, child.GetLength(group.Orientation).GridUnitType));
        }
    }

    private void HandleLayoutUpdated(object? sender, EventArgs e)
    {
        if (_isApplying || _manager.Layout is not { RootPanel: { } rootPanel })
            return;

        _isApplying = true;

        try
        {
            ApplyToGroup(rootPanel, new Size(double.PositiveInfinity, double.PositiveInfinity));

            foreach (LayoutFloatingWindowControl window in _manager.FloatingWindows)
                ApplyToWindow(window);
        }
        finally
        {
            _isApplying = false;
        }
    }

    // The window gets the minimum of what it holds and whatever it draws around that.
    private void ApplyToWindow(LayoutFloatingWindowControl window)
    {
        if (window.Model is not ILayoutContainer model || model.Children.OfType<ILayoutOrientableGroup>().FirstOrDefault() is not { } group)
            return;

        ApplyToGroup(group, new Size(double.PositiveInfinity, double.PositiveInfinity));

        if (window.WindowState != WindowState.Normal || window.ActualWidth <= 0.0 || !s_groups.TryGetValue(group, out Grid? grid))
            return;

        Size space = LayoutInformation.GetLayoutSlot(grid).Size;

        if (space.Width <= 0.0 || space.Height <= 0.0)
            return;

        Size minimum = GetMinimum(group);
        Rect screen = SystemParameters.WorkArea;
        double width = Math.Min(Math.Ceiling(minimum.Width + Math.Max(window.ActualWidth - space.Width, 0.0) - Tolerance), screen.Width);
        double height = Math.Min(Math.Ceiling(minimum.Height + Math.Max(window.ActualHeight - space.Height, 0.0) - Tolerance), screen.Height);

        if (window.MinWidth != width)
            window.MinWidth = width;

        if (window.MinHeight != height)
            window.MinHeight = height;
    }

    /// <summary>Holds the minimums inside one group, and then inside the groups in it.</summary>
    /// <param name="group">The group.</param>
    /// <param name="held">The minimum that the group itself got; infinite for the outermost group.</param>
    private void ApplyToGroup(ILayoutOrientableGroup group, Size held)
    {
        if (!s_groups.TryGetValue(group, out Grid? grid))
            return;

        Orientation orientation = group.Orientation;

        // The size of a grid that does not fit is the one it asks for; the slot is the space it has.
        Size space = LayoutInformation.GetLayoutSlot(grid).Size;
        double available = Along(space, orientation);

        if (available <= 0.0 || Across(space, orientation) <= 0.0)
            return;

        DockElement[] children = [.. DockElement.ChildrenOf(group).Where(static child => child.IsVisible)];

        // The rows and columns are built after the children changed; until then there is nothing to write to.
        if (children.Length == 0 || DefinitionCount(grid, orientation) != grid.Children.Count)
            return;

        double splitter = SplitterLength(orientation);
        double across = Math.Min(Across(held, orientation), Across(space, orientation));
        Size[] stated = [.. children.Select(child => WithScrollBar(GetMinimum(child.Model), orientation, across))];
        double[] minimums = DockSpace.FitMinimums([.. stated.Select(size => Along(size, orientation))], [.. children.Select(child => Along(GetFloor(child.Model), orientation))], available - (splitter * (children.Length - 1)));
        double[] lengths = FitLengths(children, orientation, minimums, available - (splitter * (children.Length - 1)));

        // AvalonDock counts the splitters of a group more than once when it adds up the minimums that a splitter of an outer group respects.
        double uncounted = Math.Max(minimums.Sum() + (splitter * children.Length * (children.Length - 1)) - available, 0.0) / children.Length;

        for (int i = 0; i < children.Length; i++)
        {
            DockElement child = children[i];

            child.SetMinimum(orientation, minimums[i] - uncounted);
            child.SetMinimum(Other(orientation), Math.Min(Across(stated[i], orientation), across));

            if (FindControl(grid, child.Model) is not { } control)
                continue;

            bool isPixels = child.GetLength(orientation).IsAbsolute;

            if (isPixels && Math.Abs(child.GetLength(orientation).Value - lengths[i]) >= Tolerance)
                child.Shrink(orientation, lengths[i]);

            WriteDefinition(grid, control, orientation, minimums[i], isPixels ? lengths[i] : null);

            if (child.Model is ILayoutOrientableGroup inner)
                ApplyToGroup(inner, orientation == Orientation.Horizontal ? new Size(minimums[i], across) : new Size(across, minimums[i]));
        }
    }

    // A column that is too low for its panels scrolls down, and is wider by the bar so that it does not have to scroll across as well.
    private static Size WithScrollBar(Size minimum, Orientation orientation, double across)
        => orientation == Orientation.Horizontal && minimum.Height - across >= Tolerance ? new Size(minimum.Width + Defaults.ScrollBar_Width, minimum.Height) : minimum;

    // The lengths of the elements that have one in pixels; the others share the rest.
    private static double[] FitLengths(DockElement[] children, Orientation orientation, double[] minimums, double available)
    {
        var lengths = new double[children.Length];
        double rest = available;
        double excess = 0.0;

        for (int i = 0; i < children.Length; i++)
        {
            lengths[i] = minimums[i];
            rest -= minimums[i];

            if (!children[i].GetLength(orientation).IsAbsolute)
                continue;

            lengths[i] = Math.Max(children[i].GetWantedPixels(orientation), minimums[i]);
            excess += lengths[i] - minimums[i];
        }

        if (excess <= rest)
            return lengths;

        for (int i = 0; i < children.Length; i++)
            lengths[i] = Math.Floor(minimums[i] + ((lengths[i] - minimums[i]) * Math.Max(rest, 0.0) / excess));

        return lengths;
    }

    private static void WriteDefinition(Grid grid, UIElement control, Orientation orientation, double minimum, double? pixels)
    {
        if (orientation == Orientation.Horizontal)
        {
            ColumnDefinition column = grid.ColumnDefinitions[Grid.GetColumn(control)];

            if (Math.Abs(column.MinWidth - minimum) >= Tolerance)
                column.MinWidth = minimum;

            if (pixels is { } width && Math.Abs(column.Width.Value - width) >= Tolerance)
                column.Width = new GridLength(width);
        }
        else
        {
            RowDefinition row = grid.RowDefinitions[Grid.GetRow(control)];

            if (Math.Abs(row.MinHeight - minimum) >= Tolerance)
                row.MinHeight = minimum;

            if (pixels is { } height && Math.Abs(row.Height.Value - height) >= Tolerance)
                row.Height = new GridLength(height);
        }
    }

    private Size GetMinimum(ILayoutElement element)
        => Add(element, DockMinimumSizes.GetPaneMinimum);

    private Size GetFloor(ILayoutElement element)
        => Add(element, static _ => DockMinimumSizes.Floor);

    // Along a group the sizes of its elements add up, with the splitters between them; across it the largest counts.
    private Size Add(ILayoutElement element, Func<ILayoutContainer, Size> ofPane)
    {
        if (element is not ILayoutOrientableGroup group)
            return element is ILayoutContainer pane ? ofPane(pane) : default;

        double along = 0.0;
        double across = 0.0;
        int count = 0;

        foreach (DockElement child in DockElement.ChildrenOf(group))
        {
            if (!child.IsVisible)
                continue;

            Size size = Add(child.Model, ofPane);

            along += Along(size, group.Orientation);
            across = Math.Max(across, Across(size, group.Orientation));
            count++;
        }

        along += Math.Max(count - 1, 0) * SplitterLength(group.Orientation);

        return group.Orientation == Orientation.Horizontal ? new Size(along, across) : new Size(across, along);
    }

    private double SplitterLength(Orientation orientation)
        => orientation == Orientation.Horizontal ? _manager.GridSplitterWidth : _manager.GridSplitterHeight;

    private static FrameworkElement? FindControl(Grid grid, ILayoutElement model)
        => grid.Children.OfType<FrameworkElement>().FirstOrDefault(child => child is ILayoutControl control && ReferenceEquals(control.Model, model));

    private static int DefinitionCount(Grid grid, Orientation orientation)
        => orientation == Orientation.Horizontal ? grid.ColumnDefinitions.Count : grid.RowDefinitions.Count;

    private static double Along(Size size, Orientation orientation)
        => orientation == Orientation.Horizontal ? size.Width : size.Height;

    private static double Across(Size size, Orientation orientation)
        => orientation == Orientation.Horizontal ? size.Height : size.Width;

    private static Orientation Other(Orientation orientation)
        => orientation == Orientation.Horizontal ? Orientation.Vertical : Orientation.Horizontal;
}
