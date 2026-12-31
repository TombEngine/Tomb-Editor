using DarkUI.WPF.Extensions;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using TombIDE.ScriptingStudio.Workbench;

namespace TombIDE.ScriptingStudio.Features.ScriptCatalog;

/// <summary>
/// The Script Catalog pane. The view model owns the categories, the rows, the search and the copy; the view builds the columns of the grid for the selected category
/// (they differ for each catalog), tells the view model which column is the current one, builds the copy items of the row menu, and turns the keys of the
/// closed drop-down into category changes (the wheel is the DarkUI combo box wheel, which needs the focus unless the app says otherwise).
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

		// The pane cycles the categories on Ctrl+PageUp and Ctrl+PageDown from the box, the search box and the grid, so the studio leaves the two keys to the catalog (they switch the tab elsewhere).
		StudioKeyGate.SetKeepsPageKeys(this, true);
		PreviewKeyDown += HandleCategoryKeyDown;

		_viewModel = viewModel;
		DataContext = viewModel;

		viewModel.PropertyChanging += HandleViewModelPropertyChanging;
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

	private void HandleViewModelPropertyChanging(object? sender, PropertyChangingEventArgs e)
	{
		if (e.PropertyName != nameof(ScriptCatalogViewModel.SelectedCategory) || !Grid.IsKeyboardFocusWithin)
			return;

		// The change of the category removes the cell that has the focus, and the focus would leave the pane with it: the next key would go to the window. The grid itself stays, so it takes the focus
		// first, and a cell of the new category takes it over when the grid has made its rows.
		Grid.Focus();
		Dispatcher.BeginInvoke(DispatcherPriority.Loaded, FocusCurrentColumn);
	}

	private void FocusCurrentColumn()
	{
		if (!Grid.IsKeyboardFocused || Grid.Items.Count == 0)
			return;

		// The current cell names the column that Ctrl+C copies, so it is the column of the view model. The grid hides the columns that do not fit; it keeps the focus itself when that one is hidden.
		DataGridColumn? column = _indexes.FirstOrDefault(pair => pair.Value == _viewModel.CurrentColumnIndex).Key;

		if (column is { Visibility: Visibility.Visible })
			Grid.CurrentCell = new DataGridCellInfo(Grid.SelectedItem ?? Grid.Items[0], column);
	}

	private void HandleViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
	{
		if (e.PropertyName == nameof(ScriptCatalogViewModel.SelectedCategory))
			BuildColumns();

		if (e.PropertyName == nameof(ScriptCatalogViewModel.SearchText) && _viewModel.SelectedRow is { } row)
			Grid.ScrollIntoView(row);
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

			menu.Items.Add(CatalogMenuItems.Create(_viewModel.GetCopyLabel(index), () => _viewModel.CopyColumn(index)));
		}

		menu.Items.Add(new Separator());
		menu.Items.Add(CatalogMenuItems.Create(_viewModel.CopyRowLabel, _viewModel.CopyRow));
		menu.Items.Add(CatalogMenuItems.Create(_viewModel.OpenDescriptionLabel, _viewModel.OpenDescription, CatalogMenuIcons.Description));

		return menu;
	}

	private void HandleContextMenuOpening(object sender, ContextMenuEventArgs e)
	{
		if (CreateRowMenu() is { } menu)
			Grid.ContextMenu = menu;
		else
			e.Handled = true;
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

	private void HandleCategoryKeyDown(object sender, KeyEventArgs e)
	{
		// Ctrl+PageUp and Ctrl+PageDown cycle the categories, whatever control of the pane has the focus.
		if (e.KeyboardDevice.Modifiers == ModifierKeys.Control && e.Key is Key.PageUp or Key.PageDown)
		{
			_viewModel.MoveCategory(e.Key == Key.PageDown ? 1 : -1);
			e.Handled = true;
		}
	}
}
