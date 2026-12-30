using AvalonDock;
using AvalonDock.Layout;
using System;
using System.Linq;
using System.Windows.Controls;

namespace TombIDE.ScriptingStudio.Workbench.Panes;

/// <summary>
/// Keeps the direction of a dock while the presenter finds the place of a pane that the layout does not have.
/// </summary>
/// <remarks>
/// For such a pane the presenter needs the row in which the documents stand. When the outermost panel is a column and the documents do not stand in a row directly in it, as with a pane that the user has dragged to the bottom
/// of the whole window, the presenter turns the outermost panel into the row, also when the pane then goes elsewhere, and what was at the bottom is at the right. Here the column is put into a row before that, and it is the
/// outermost panel again afterwards when no pane has come into the row.
/// </remarks>
internal static class DockDirection
{
	/// <summary>
	/// Runs a change in which the presenter adds panes or restores a layout.
	/// </summary>
	/// <param name="dock">The docking manager.</param>
	/// <param name="change">The change.</param>
	public static void Keep(DockingManager dock, Action change)
	{
		LayoutPanel? row = Wrap(dock.Layout);

		// A restore gives the dock a new layout, and only then finds the places in it.
		dock.LayoutChanged += HandleLayoutChanged;

		try
		{
			change();
		}
		finally
		{
			dock.LayoutChanged -= HandleLayoutChanged;
			Unwrap(dock.Layout, row);
		}

		void HandleLayoutChanged(object? sender, EventArgs e)
			=> row = Wrap(dock.Layout);
	}

	// Gives the new row, or null when the presenter does not turn the layout.
	private static LayoutPanel? Wrap(LayoutRoot layout)
	{
		LayoutPanel column = layout.RootPanel;

		if (column.Orientation is not Orientation.Vertical
			|| column.Descendents().OfType<ILayoutDocumentPane>().FirstOrDefault()?.Parent is LayoutPanel { Orientation: Orientation.Horizontal } documents && documents.Parent == column)
		{
			return null;
		}

		var row = new LayoutPanel { Orientation = Orientation.Horizontal };

		layout.RootPanel = row;
		row.Children.Add(column);

		return row;
	}

	private static void Unwrap(LayoutRoot layout, LayoutPanel? row)
	{
		if (row is null || layout.RootPanel != row || row.Children is not [LayoutPanel column])
			return;

		layout.RootPanel = column;
		row.Children.Clear();
	}
}
