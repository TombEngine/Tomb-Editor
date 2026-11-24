using DarkUI.WPF.Extensions;
using System.Collections.Generic;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace TombIDE.ScriptingStudio.Features.ScriptCatalog;

/// <summary>
/// The Script Catalog pane. The view model owns the categories, the rows, the search and the copy; the view builds the columns of the grid for the selected category
/// (they differ for each catalog), tells the view model which column is the current one, builds the copy items of the row menu, and turns the keys and the wheel over
/// the closed drop-down into category changes.
/// </summary>
internal sealed partial class ScriptCatalogView : UserControl
{
	private readonly ScriptCatalogViewModel _viewModel;
	private readonly Dictionary<DataGridColumn, int> _indexes = [];

	/// <summary>
	/// Initializes a new instance of the <see cref="ScriptCatalogView"/> class.
	/// </summary>
	/// <param name="viewModel">The view model.</param>
	public ScriptCatalogView(ScriptCatalogViewModel viewModel)
	{
		InitializeComponent();

		_viewModel = viewModel;
		DataContext = viewModel;

		viewModel.PropertyChanged += HandleViewModelPropertyChanged;

		Loaded += async (_, _) =>
		{
			if (!viewModel.IsLoaded)
				await viewModel.LoadAsync();
		};

		BuildColumns();
	}

	/// <summary>
	/// Gets the grid of the rows.
	/// </summary>
	internal DataGrid RowGrid => Grid;

	private void HandleViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
	{
		if (e.PropertyName == nameof(ScriptCatalogViewModel.SelectedCategory))
			BuildColumns();
	}

	private void BuildColumns()
	{
		// The sort of the last category names columns that are gone.
		Grid.Items.SortDescriptions.Clear();
		Grid.Columns.Clear();
		_indexes.Clear();

		if (_viewModel.SelectedCategory is not { } category)
			return;

		// The columns are the shown ones of the catalog; the value of a column is the value at its place in the row, which includes the hidden long texts.
		foreach (CatalogGridColumn column in CatalogGridColumns.Create(category, includeLongText: false, _viewModel.GetShortHeader))
		{
			Grid.Columns.Add(column.Column);
			_indexes[column.Column] = column.Index;
		}
	}

	private void HandleCurrentCellChanged(object? sender, System.EventArgs e)
	{
		if (Grid.CurrentCell.Column is { } column && _indexes.TryGetValue(column, out int index))
			_viewModel.SetCurrentColumn(index);
	}

	private void HandleGridMouseDown(object sender, MouseButtonEventArgs e)
	{
		// A value in the details of the selected row (a column that does not fit) can become the current cell too.
		if (e.OriginalSource is FrameworkElement { DataContext: HiddenColumnValue { Column: { } column } } && _indexes.TryGetValue(column, out int index))
			_viewModel.SetCurrentColumn(index);
	}

	private void HandleGridRightMouseDown(object sender, MouseButtonEventArgs e)
	{
		// The row under the pointer is the row of the menu.
		for (DependencyObject? source = e.OriginalSource as DependencyObject; source is not null; source = VisualTreeHelper.GetParent(source))
		{
			if (source is DataGridRow row)
			{
				row.IsSelected = true;

				if (e.OriginalSource is FrameworkElement { DataContext: HiddenColumnValue { Column: { } hidden } } && _indexes.TryGetValue(hidden, out int index))
					_viewModel.SetCurrentColumn(index);

				return;
			}
		}
	}

	/// <summary>
	/// Makes the context menu of the selected row: one <c>Copy</c> item for each column of the catalog (the long fields included), "Copy row" and "Open description".
	/// </summary>
	/// <returns>The menu, or <see langword="null"/> when no row is selected.</returns>
	internal ContextMenu? CreateRowMenu()
	{
		if (_viewModel.SelectedRow is null || _viewModel.SelectedCategory is not { } category)
			return null;

		var menu = new ContextMenu();

		for (int i = 0; i < category.Catalog.Columns.Count; i++)
		{
			int index = i;

			menu.Items.Add(CreateItem(_viewModel.GetCopyLabel(index), () => _viewModel.CopyColumn(index)));
		}

		menu.Items.Add(new Separator());
		menu.Items.Add(CreateItem(_viewModel.CopyRowLabel, _viewModel.CopyRow));
		menu.Items.Add(CreateItem(_viewModel.OpenDescriptionLabel, _viewModel.OpenDescription));

		return menu;
	}

	private void HandleContextMenuOpening(object sender, ContextMenuEventArgs e)
	{
		if (CreateRowMenu() is { } menu)
			Grid.ContextMenu = menu;
		else
			e.Handled = true;
	}

	private static MenuItem CreateItem(string header, System.Action action)
	{
		var item = new MenuItem { Header = header };

		item.Click += (_, _) => action();

		return item;
	}

	private void HandleGridDoubleClick(object sender, MouseButtonEventArgs e)
	{
		// A double-click on a row (not on a header or a scroll bar) opens its description.
		for (DependencyObject? source = e.OriginalSource as DependencyObject; source is not null; source = VisualTreeHelper.GetParent(source))
		{
			if (source is DataGridRow)
			{
				_viewModel.OpenDescription();
				e.Handled = true;

				return;
			}
		}
	}

	private void HandleComboKeyDown(object sender, KeyEventArgs e)
	{
		// Ctrl+PageUp and Ctrl+PageDown cycle the categories, open or closed.
		if (Keyboard.Modifiers == ModifierKeys.Control && e.Key is Key.PageUp or Key.PageDown)
		{
			_viewModel.MoveCategory(e.Key == Key.PageDown ? 1 : -1);
			e.Handled = true;
		}
	}

	private void HandleComboWheel(object sender, MouseWheelEventArgs e)
	{
		// The wheel over the closed box changes the category (the open list scrolls by itself).
		if (!Categories.IsDropDownOpen)
		{
			_viewModel.MoveCategory(e.Delta < 0 ? 1 : -1);
			e.Handled = true;
		}
	}
}
