#nullable enable

using DarkUI.WPF.Extensions;
using System.ComponentModel;
using System.Windows.Controls;
using System.Windows.Data;

namespace TombEditor.Features.LevelProblems;

/// <summary>The panel of the level problems.</summary>
public partial class LevelProblemsView : UserControl
{
	private LevelProblemsViewModel? _viewModel;

	/// <summary>Initializes a new instance of the <see cref="LevelProblemsView"/> class, which shows nothing before it is attached.</summary>
	public LevelProblemsView()
	{
		InitializeComponent();
	}

	/// <summary>Shows the problems of the open level from now on.</summary>
	/// <param name="viewModel">The view model, which the panel ends.</param>
	internal void Attach(LevelProblemsViewModel viewModel)
	{
		_viewModel = viewModel;
		_viewModel.SelectedRowReached += FocusSelectedRow;
		DataContext = viewModel;
	}

	/// <summary>Ends the panel.</summary>
	public void Cleanup()
	{
		if (_viewModel is null)
			return;

		_viewModel.SelectedRowReached -= FocusSelectedRow;
		_viewModel.Cleanup();
	}

	/// <summary>Gives the keyboard focus to the list of the problems, or to the button of the check while the list is empty.</summary>
	public void FocusList()
	{
		if (ProblemsGrid.HasItems)
			ProblemsGrid.Focus();
		else
			CheckButton.Focus();
	}

	private void FocusSelectedRow()
	{
		if (ProblemsGrid.SelectedItem is not { } row)
			return;

		bool hasFocus = ProblemsGrid.IsKeyboardFocusWithin;

		// Without a layout, a row that was out of sight has no cells yet.
		ProblemsGrid.ScrollIntoView(row);
		ProblemsGrid.UpdateLayout();

		if (hasFocus && (ProblemsGrid.CurrentColumn ?? ProblemsGrid.Columns[0]).GetCellContent(row).FindVisualAncestorOrSelf<DataGridCell>() is { } cell)
			cell.Focus();
	}

	// The view model orders the rows, because the grid would tear the places from their problem.
	private void HandleSorting(object sender, DataGridSortingEventArgs e)
	{
		e.Handled = true;
		_viewModel?.SortBy(e.Column.SortMemberPath);
	}

	// The grid takes the arrows from its headers whenever it gets other rows.
	private void HandleTargetUpdated(object? sender, DataTransferEventArgs e)
	{
		if (_viewModel is null || e.Property != ItemsControl.ItemsSourceProperty)
			return;

		foreach (DataGridColumn column in ProblemsGrid.Columns)
		{
			column.SortDirection = column.SortMemberPath != _viewModel.SortProperty ? null
				: _viewModel.IsSortedDescending ? ListSortDirection.Descending : ListSortDirection.Ascending;
		}
	}
}
