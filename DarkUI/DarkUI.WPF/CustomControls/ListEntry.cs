using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;

namespace DarkUI.WPF.CustomControls;

/// <summary>
/// Moves the keyboard focus from a search box into the list that it filters: to the selected row, or to the first row, which is selected then, when no row that the list shows is
/// selected. An empty list does not take the focus. A list of controls that takes no focus itself gives it to its first control.
/// </summary>
internal static class ListEntry
{
    /// <summary>Enters a list.</summary>
    /// <param name="list">A list box, a tab control, a data grid, a tree view, or another control, which only takes the focus or gives it to its first control.</param>
    public static void Enter(FrameworkElement list)
    {
        switch (list)
        {
            case DataGrid grid:
                EnterGrid(grid);
                break;

            case Selector selector:
                EnterSelector(selector);
                break;

            case TreeView tree:
                EnterTree(tree);
                break;

            default:
                if (!list.Focus())
                    _ = list.MoveFocus(new TraversalRequest(FocusNavigationDirection.First));

                break;
        }
    }

    private static void EnterSelector(Selector list)
    {
        if (list.SelectedIndex >= 0)
        {
            _ = GetContainer(list, list.SelectedIndex)?.Focus();

            return;
        }

        // A row that cannot be chosen, such as a heading, is passed over.
        for (int i = 0; i < list.Items.Count; i++)
        {
            if (GetContainer(list, i) is not { Focusable: true, IsEnabled: true } row)
                continue;

            list.SetCurrentValue(Selector.SelectedIndexProperty, i);
            _ = row.Focus();

            return;
        }
    }

    private static void EnterGrid(DataGrid grid)
    {
        if (grid.Items.Count == 0)
            return;

        if (grid.SelectedIndex < 0)
            grid.SetCurrentValue(Selector.SelectedIndexProperty, 0);

        // The focus of a grid is in a cell: the current column stays when the grid shows it.
        DataGridColumn? column = grid.CurrentColumn is { Visibility: Visibility.Visible } current
            ? current
            : grid.Columns.Where(static column => column.Visibility == Visibility.Visible).MinBy(static column => column.DisplayIndex);

        if (column is null)
            return;

        object item = grid.SelectedItem;

        grid.ScrollIntoView(item, column);
        grid.UpdateLayout();
        grid.CurrentCell = new DataGridCellInfo(item, column);

        if (column.GetCellContent(item)?.Parent is DataGridCell cell)
            _ = cell.Focus();
        else
            _ = grid.Focus();
    }

    // The branches of a tree are open while it is filtered, and the first row that is no branch is the first match. A tree view selects the row that takes the focus.
    private static void EnterTree(TreeView tree)
    {
        TreeViewItem? row = FindRow(tree, static row => row.IsSelected)
            ?? FindRow(tree, static row => !row.HasItems)
            ?? FindRow(tree, static _ => true);

        row?.BringIntoView();
        _ = row?.Focus();
    }

    private static TreeViewItem? FindRow(ItemsControl parent, Func<TreeViewItem, bool> matches)
    {
        parent.UpdateLayout();

        for (int i = 0; i < parent.Items.Count; i++)
        {
            if (parent.ItemContainerGenerator.ContainerFromIndex(i) is not TreeViewItem row)
                continue;

            if (matches(row))
                return row;

            if (row.IsExpanded && FindRow(row, matches) is { } found)
                return found;
        }

        return null;
    }

    private static UIElement? GetContainer(Selector list, int index)
    {
        (list as ListBox)?.ScrollIntoView(list.Items[index]);
        list.UpdateLayout();

        return list.ItemContainerGenerator.ContainerFromIndex(index) as UIElement;
    }
}
