using CommunityToolkit.Mvvm.Input;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using TombIDE.ScriptingStudio.Icons;

namespace TombIDE.ScriptingStudio.Features.ScriptCatalog;

/// <summary>
/// The table tab of a category (plan T18, "Open as table"): the whole catalog as a read-only, full-width, sortable grid in the reference split, long texts included,
/// with the copy of the pane: Ctrl+C copies the current cell, Ctrl+Shift+C the row, and the context menu one column or the row; the copies use the raw values.
/// </summary>
internal sealed class CatalogTableView : UserControl
{
	private readonly CatalogCategory _category;
	private readonly Action<string> _copy;
	private readonly Func<int, string> _copyLabel;
	private readonly string _copyRowLabel;
	private readonly Action<CatalogRowItem>? _open;
	private readonly string _openLabel;
	private readonly Dictionary<DataGridColumn, int> _indexes = [];

	/// <summary>
	/// Initializes a new instance of the <see cref="CatalogTableView"/> class.
	/// </summary>
	/// <param name="category">The category the table shows.</param>
	/// <param name="copy">Puts a text on the clipboard.</param>
	/// <param name="copyLabel">Gives the label of the item that copies a column, from the position of the column.</param>
	/// <param name="copyRowLabel">The label of the item that copies the row.</param>
	/// <param name="shortHeader">Gives the localized short label of a column, from its id.</param>
	/// <param name="open">Shows the definition of a row when it is double-clicked or Enter is pressed, or <see langword="null"/> for none.</param>
	/// <param name="openLabel">The label of the context menu item that shows the definition.</param>
	public CatalogTableView(
		CatalogCategory category,
		Action<string> copy,
		Func<int, string> copyLabel,
		string copyRowLabel,
		Func<string, string?>? shortHeader = null,
		Action<CatalogRowItem>? open = null,
		string openLabel = "")
	{
		_open = open;
		_openLabel = openLabel;

		_category = category;
		_copy = copy;
		_copyLabel = copyLabel;
		_copyRowLabel = copyRowLabel;

		Grid = new DataGrid
		{
			AutoGenerateColumns = false,
			IsReadOnly = true,
			SelectionUnit = DataGridSelectionUnit.FullRow,
			SelectionMode = DataGridSelectionMode.Single,
			HeadersVisibility = DataGridHeadersVisibility.Column,
			GridLinesVisibility = DataGridGridLinesVisibility.None,
			ClipboardCopyMode = DataGridClipboardCopyMode.None,
			CanUserAddRows = false,
			CanUserDeleteRows = false,
			ItemsSource = category.Rows
		};

		VirtualizingPanel.SetIsVirtualizing(Grid, true);
		VirtualizingPanel.SetVirtualizationMode(Grid, VirtualizationMode.Recycling);

		foreach (CatalogGridColumn column in CatalogGridColumns.Create(category, includeLongText: true, shortHeader))
		{
			Grid.Columns.Add(column.Column);
			_indexes[column.Column] = column.Index;
		}

		Grid.InputBindings.Add(new KeyBinding(new RelayCommand(CopyCell), Key.C, ModifierKeys.Control));
		Grid.InputBindings.Add(new KeyBinding(new RelayCommand(CopyRow), Key.C, ModifierKeys.Control | ModifierKeys.Shift));
		Grid.InputBindings.Add(new KeyBinding(new RelayCommand(OpenSelected), Key.Return, ModifierKeys.None));
		Grid.ContextMenuOpening += HandleContextMenuOpening;
		Grid.PreviewMouseRightButtonDown += HandleRightButtonDown;
		Grid.MouseDoubleClick += HandleDoubleClick;

		Content = Grid;
	}

	/// <summary>
	/// Gets the grid.
	/// </summary>
	public DataGrid Grid { get; }

	/// <summary>
	/// Gets the category the table shows.
	/// </summary>
	public CatalogCategory Category => _category;

	/// <summary>
	/// Copies the raw value of the current cell.
	/// </summary>
	public void CopyCell()
	{
		if (Grid.SelectedItem is CatalogRowItem row && Grid.CurrentCell.Column is { } column && _indexes.TryGetValue(column, out int index))
			_copy(row.Values[index]);
	}

	/// <summary>
	/// Copies the raw values of the selected row, tab separated.
	/// </summary>
	public void CopyRow()
	{
		if (Grid.SelectedItem is CatalogRowItem row)
			_copy(string.Join('\t', row.Values));
	}

	/// <summary>
	/// Shows the definition of the selected row, as a double click and Enter do.
	/// </summary>
	public void OpenSelected()
	{
		if (Grid.SelectedItem is CatalogRowItem row)
			_open?.Invoke(row);
	}

	private void HandleDoubleClick(object sender, MouseButtonEventArgs e)
	{
		// A double click on a row (not on a header or a scroll bar) shows its definition beside the table.
		for (DependencyObject? source = e.OriginalSource as DependencyObject; source is not null; source = VisualTreeHelper.GetParent(source))
		{
			if (source is DataGridRow { Item: CatalogRowItem row })
			{
				_open?.Invoke(row);
				e.Handled = true;

				return;
			}
		}
	}

	private void HandleRightButtonDown(object sender, MouseButtonEventArgs e)
	{
		// The row under the pointer is the row of the menu.
		for (DependencyObject? source = e.OriginalSource as DependencyObject; source is not null; source = VisualTreeHelper.GetParent(source))
		{
			if (source is DataGridRow row)
			{
				row.IsSelected = true;

				return;
			}
		}
	}

	private void HandleContextMenuOpening(object sender, ContextMenuEventArgs e)
	{
		if (CreateRowMenu() is { } menu)
			Grid.ContextMenu = menu;
		else
			e.Handled = true;
	}

	/// <summary>
	/// Makes the context menu of the selected row: one <c>Copy</c> item for each column, "Copy row" and "Open description".
	/// </summary>
	/// <returns>The menu, or <see langword="null"/> when no row is selected.</returns>
	internal ContextMenu? CreateRowMenu()
	{
		if (Grid.SelectedItem is not CatalogRowItem row)
			return null;

		var menu = new ContextMenu();

		foreach (int index in _indexes.Values.OrderBy(static value => value))
		{
			int captured = index;

			menu.Items.Add(CreateItem(_copyLabel(index), () => _copy(row.Values[captured])));
		}

		menu.Items.Add(new Separator());
		menu.Items.Add(CreateItem(_copyRowLabel, CopyRow));

		if (_open is not null)
			menu.Items.Add(CreateItem(_openLabel, OpenSelected, CatalogMenuIcons.Description));

		return menu;
	}

	private static MenuItem CreateItem(string header, Action action, string icon = CatalogMenuIcons.Copy)
	{
		var item = new MenuItem { Header = header, Icon = new SvgIconImage { Icon = icon } };

		item.Click += (_, _) => action();

		return item;
	}
}
