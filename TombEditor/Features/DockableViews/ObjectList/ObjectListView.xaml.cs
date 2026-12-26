#nullable enable

using System.ComponentModel;
using System.Linq;
using System.Windows.Controls;

namespace TombEditor.Features.DockableViews.ObjectList;

public partial class ObjectListView : UserControl
{
	private ObjectListViewModel? _viewModel;
	private bool _isShowingSelection;

	public ObjectListView()
	{
		InitializeComponent();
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
			_viewModel?.SelectRows([.. ObjectsList.SelectedItems.Cast<ObjectEntry>()]);
	}
}
