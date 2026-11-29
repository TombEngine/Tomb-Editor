using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using TombIDE.Presentation.LevelManager;
using TombLib.WPF;

namespace TombIDE.Wpf.Views;

/// <summary>
/// The list pane of the Level Manager (plan step 6.1). The view model does the work; the code behind has only what the view itself must handle: a double click on a row, the right button that
/// selects the row under the pointer (the menu and its keys act on the selected level), and the drag that reorders the rows with its insertion marker.
/// </summary>
public partial class LevelListView : UserControl
{
	private const string DragFormat = nameof(LevelRowViewModel);

	private Point _dragStart;
	private LevelRowViewModel? _dragRow;

	/// <summary>
	/// Creates the view.
	/// </summary>
	public LevelListView()
		=> InitializeComponent();

	private LevelListViewModel? Model => DataContext as LevelListViewModel;

	private void OnListDoubleClick(object sender, MouseButtonEventArgs e)
	{
		// Only a double click on a row opens it: the scroll bar, the empty part of the list and the buttons of a row do nothing.
		if (e.OriginalSource is DependencyObject source && source.FindAncestorOrSelf<ListBoxItem>() is not null && source.FindAncestorOrSelf<Button>() is null && Model?.OpenInEditorCommand.CanExecute(null) == true)
			Model.OpenInEditorCommand.Execute(null);
	}

	private void OnListRightButtonDown(object sender, MouseButtonEventArgs e)
	{
		if (e.OriginalSource is DependencyObject source && source.FindAncestorOrSelf<ListBoxItem>() is { } item)
		{
			item.IsSelected = true;

			_ = item.Focus();
		}
	}

	private void OnListMouseDown(object sender, MouseButtonEventArgs e)
	{
		_dragStart = e.GetPosition(null);

		// A button of a row is a click, never the start of a drag.
		_dragRow = e.OriginalSource is DependencyObject source && source.FindAncestorOrSelf<Button>() is null && source.FindAncestorOrSelf<ListBoxItem>() is { DataContext: LevelRowViewModel row } ? row : null;
	}

	private void OnListMouseMove(object sender, MouseEventArgs e)
	{
		if (e.LeftButton != MouseButtonState.Pressed || _dragRow is not { } row || Model is not { CanReorder: true })
			return;

		Point position = e.GetPosition(null);

		if (Math.Abs(position.X - _dragStart.X) < SystemParameters.MinimumHorizontalDragDistance && Math.Abs(position.Y - _dragStart.Y) < SystemParameters.MinimumVerticalDragDistance)
			return;

		_dragRow = null;

		var container = LevelList.ItemContainerGenerator.ContainerFromItem(row) as ListBoxItem;

		// The dragged row dims, and the marker shows where it lands.
		if (container is not null)
			container.Opacity = 0.4;

		try
		{
			_ = DragDrop.DoDragDrop(LevelList, new DataObject(DragFormat, row), DragDropEffects.Move);
		}
		finally
		{
			if (container is not null)
				container.Opacity = 1.0;

			InsertionMarker.Visibility = Visibility.Collapsed;
		}
	}

	private void OnListDragOver(object sender, DragEventArgs e)
	{
		if (!e.Data.GetDataPresent(DragFormat) || Model is not { CanReorder: true })
		{
			e.Effects = DragDropEffects.None;
			e.Handled = true;

			return;
		}

		FindInsertion(e.GetPosition(ListHost), out _, out double markerY);

		InsertionMarker.Margin = new Thickness(0, Math.Max(0, markerY - 1), 0, 0);
		InsertionMarker.Visibility = Visibility.Visible;

		e.Effects = DragDropEffects.Move;
		e.Handled = true;
	}

	private void OnListDragLeave(object sender, DragEventArgs e)
		=> InsertionMarker.Visibility = Visibility.Collapsed;

	private void OnListDrop(object sender, DragEventArgs e)
	{
		InsertionMarker.Visibility = Visibility.Collapsed;

		if (e.Data.GetData(DragFormat) is LevelRowViewModel row && Model is { CanReorder: true } model)
		{
			FindInsertion(e.GetPosition(ListHost), out int index, out _);

			_ = model.MoveRowAsync(row, index);
		}

		e.Handled = true;
	}

	// The place that a row dropped at this point of the list takes: above the row whose middle is below the pointer, or below the last row. The marker is drawn at the edge of that place.
	private void FindInsertion(Point pointer, out int index, out double markerY)
	{
		index = LevelList.Items.Count;
		markerY = 0.0;

		for (int i = 0; i < LevelList.Items.Count; i++)
		{
			if (LevelList.ItemContainerGenerator.ContainerFromIndex(i) is not ListBoxItem container)
				continue;

			double top = container.TransformToAncestor(ListHost).Transform(new Point(0.0, 0.0)).Y;
			double bottom = top + container.ActualHeight;

			markerY = bottom;

			if (pointer.Y < top + (container.ActualHeight / 2.0))
			{
				index = i;
				markerY = top;

				return;
			}
		}
	}
}
