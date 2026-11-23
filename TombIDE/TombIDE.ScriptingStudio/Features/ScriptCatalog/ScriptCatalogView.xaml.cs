using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using TombLib.Scripting.Catalogs;

namespace TombIDE.ScriptingStudio.Features.ScriptCatalog;

/// <summary>
/// The Script Catalog pane. The view model owns the categories, the rows and the search; the view builds the columns of the grid for the selected category
/// (they differ for each catalog) and turns the keys and the wheel over the closed drop-down into category changes.
/// </summary>
internal sealed partial class ScriptCatalogView : UserControl
{
	private readonly ScriptCatalogViewModel _viewModel;

	/// <summary>
	/// Initializes a new instance of the <see cref="ScriptCatalogView"/> class.
	/// </summary>
	/// <param name="viewModel">The view model.</param>
	public ScriptCatalogView(ScriptCatalogViewModel viewModel)
	{
		InitializeComponent();

		_viewModel = viewModel;
		DataContext = viewModel;

		viewModel.PropertyChanged += (_, e) =>
		{
			if (e.PropertyName == nameof(ScriptCatalogViewModel.SelectedCategory))
				BuildColumns();
		};

		Loaded += async (_, _) =>
		{
			if (viewModel.Categories.Count == 0)
				await viewModel.LoadAsync();
		};

		BuildColumns();
	}

	private void BuildColumns()
	{
		Grid.Columns.Clear();

		if (_viewModel.SelectedCategory is not { } category)
			return;

		// The columns are the shown ones of the catalog; the value of a column is the value at its place in the row, which includes the hidden long texts.
		for (int i = 0; i < category.Catalog.Columns.Count; i++)
		{
			ScriptCatalogColumn column = category.Catalog.Columns[i];

			if (column.Kind == ScriptCatalogColumnKind.LongText)
				continue;

			Grid.Columns.Add(new DataGridTextColumn
			{
				Header = column.Header,
				Binding = new Binding($"Values[{i}]"),
				Width = column.Kind == ScriptCatalogColumnKind.Identity ? DataGridLength.SizeToCells : new DataGridLength(1.0, DataGridLengthUnitType.Star)
			});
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
