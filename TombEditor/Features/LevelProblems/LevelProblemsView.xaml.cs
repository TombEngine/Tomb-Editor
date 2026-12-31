#nullable enable

using DarkUI.WPF.Extensions;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Threading;
using TombLib.WPF;

namespace TombEditor.Features.LevelProblems;

/// <summary>The panel of the level problems.</summary>
public partial class LevelProblemsView : UserControl
{
	private readonly List<LevelProblemRow> _openRows = [];
	private readonly DispatcherTimer _closing = new();
	private readonly DispatcherTimer _statusClock = new() { Interval = TimeSpan.FromMilliseconds(250) };
	private LevelProblemsViewModel? _viewModel;
	private long _lastPress;

	/// <summary>Initializes a new instance of the <see cref="LevelProblemsView"/> class, which shows nothing before it is attached.</summary>
	public LevelProblemsView()
	{
		InitializeComponent();
		_closing.Tick += (_, _) => CloseOtherRows();
		_statusClock.Tick += (_, _) => _viewModel?.UpdateStatus();
	}

	/// <summary>Shows the problems of the open level from now on.</summary>
	/// <param name="viewModel">The view model, which the panel ends.</param>
	internal void Attach(LevelProblemsViewModel viewModel)
	{
		_viewModel = viewModel;
		_viewModel.SelectedRowReached += FocusSelectedRow;
		_viewModel.PropertyChanged += HandlePropertyChanged;
		DataContext = viewModel;
	}

	/// <summary>Ends the panel.</summary>
	public void Cleanup()
	{
		_closing.Stop();
		_statusClock.Stop();

		if (_viewModel is null)
			return;

		_viewModel.SelectedRowReached -= FocusSelectedRow;
		_viewModel.PropertyChanged -= HandlePropertyChanged;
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

	private void HandlePropertyChanged(object? sender, PropertyChangedEventArgs e)
	{
		if (e.PropertyName != nameof(LevelProblemsViewModel.IsChecking))
			return;

		_statusClock.IsEnabled = _viewModel?.IsChecking == true;

		// Only the start: the line changes a few times a second.
		if (_statusClock.IsEnabled)
			LiveText.Announce(StatusLine);

		// The button that goes away with the check hands the keyboard to the one that starts the next.
		if (!_statusClock.IsEnabled && StopButton.IsKeyboardFocused)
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

	private void HandleMouseDown(object sender, MouseButtonEventArgs e)
		=> _lastPress = Stopwatch.GetTimestamp();

	// The grid selects by the left button only. The menu is about the row under the mouse, or about all selected rows when that is one of them.
	private void HandleRightMouseDown(object sender, MouseButtonEventArgs e)
	{
		_lastPress = Stopwatch.GetTimestamp();

		if ((e.OriginalSource as DependencyObject).FindVisualAncestorOrSelf<DataGridCell>() is not { } cell)
			return;

		cell.Focus();

		if (!ProblemsGrid.SelectedItems.Contains(cell.DataContext))
			ProblemsGrid.SelectedItem = cell.DataContext;
	}

	private void HandleContextMenuOpening(object sender, ContextMenuEventArgs e)
		=> e.Handled = ProblemsGrid.SelectedItem is null || (e.OriginalSource as DependencyObject).FindVisualAncestorOrSelf<DataGridRow>() is null;

	// The selected row opens at once and grows downwards, so it stays under the mouse. The row that was open before can be above it: closed at once, it would move another row under the mouse
	// between the two clicks of a double click, or take an arrow away before the button is released.
	private void HandleSelectionChanged(object sender, SelectionChangedEventArgs e)
	{
		_viewModel?.Select([.. ProblemsGrid.SelectedItems.OfType<LevelProblemRow>()]);

		if (ProblemsGrid.SelectedItem is LevelProblemRow row)
		{
			row.IsOpen = true;

			if (!_openRows.Contains(row))
				_openRows.Add(row);
		}

		_closing.Stop();
		TimeSpan rest = TimeSpan.FromMilliseconds(GetDoubleClickTime()) - Stopwatch.GetElapsedTime(_lastPress);

		if (rest > TimeSpan.Zero)
		{
			_closing.Interval = rest;
			_closing.Start();
		}
		else
			CloseOtherRows();
	}

	private void CloseOtherRows()
	{
		_closing.Stop();

		foreach (LevelProblemRow row in _openRows.Where(row => row != ProblemsGrid.SelectedItem))
			row.IsOpen = false;

		_openRows.RemoveAll(static row => !row.IsOpen);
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

	[DllImport("user32.dll")]
	private static extern uint GetDoubleClickTime();
}
