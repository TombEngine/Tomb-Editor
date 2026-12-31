#nullable enable

using System.ComponentModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace TombEditor.Features.DockableViews.ObjectList;

public partial class ObjectListView : UserControl
{
	private ObjectListViewModel? _viewModel;
	private bool _isShowingSelection;

	public ObjectListView()
	{
		InitializeComponent();

		// The rows handle their presses.
		ObjectsList.AddHandler(MouseLeftButtonDownEvent, new MouseButtonEventHandler(ObjectsList_MouseLeftButtonDown), handledEventsToo: true);
	}

	/// <summary>Shows the objects of the selected room from now on.</summary>
	/// <param name="viewModel">The view model, which the panel ends.</param>
	internal void Attach(ObjectListViewModel viewModel)
	{
		_viewModel = viewModel;
		DataContext = viewModel;
		viewModel.PropertyChanged += OnViewModelPropertyChanged;
		ShowSelection();
	}

	public void Cleanup() => _viewModel?.Cleanup();

	private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
	{
		if (e.PropertyName == nameof(ObjectListViewModel.SelectedItems))
			ShowSelection();
	}

	// Selects the rows that the view model names, unless they are the ones that the user just selected here.
	private void ShowSelection()
	{
		if (_viewModel?.SelectedItems is not { } rows)
			return;

		if (rows.Count == ObjectsList.SelectedItems.Count && !rows.Except(ObjectsList.SelectedItems.Cast<ObjectEntry>()).Any())
			return;

		_isShowingSelection = true;

		try
		{
			ObjectsList.UnselectAll();

			foreach (ObjectEntry row in rows)
				ObjectsList.SelectedItems.Add(row);
		}
		finally
		{
			_isShowingSelection = false;
		}

		if (rows.Count > 0)
			ObjectsList.ScrollIntoView(rows[0]);
	}

	private void ObjectsList_SelectionChanged(object sender, SelectionChangedEventArgs e)
	{
		if (!_isShowingSelection)
			SelectRows();
	}

	// The list tells nothing when the user presses the row that is selected already, but its object is then what was selected last.
	private void ObjectsList_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
	{
		if (e.ClickCount == 1 && Keyboard.Modifiers == ModifierKeys.None && e.OriginalSource is DependencyObject source && ItemsControl.ContainerFromElement(ObjectsList, source) is ListBoxItem)
			SelectRows();
	}

	private void SelectRows()
		=> _viewModel?.SelectRows([.. ObjectsList.SelectedItems.Cast<ObjectEntry>()]);
}
