#nullable enable

using System.ComponentModel;
using System.Linq;
using System.Windows.Controls;
using System.Windows.Input;

namespace TombEditor.Features.DockableViews.ObjectList;

public partial class ObjectListView : UserControl
{
	private readonly ObjectListViewModel _viewModel;
	private bool _isShowingSelection;

	public ObjectListView()
	{
		InitializeComponent();
		_viewModel = new ObjectListViewModel(Editor.Instance);
		DataContext = _viewModel;
		_viewModel.PropertyChanged += OnViewModelPropertyChanged;
		ShowSelection();
	}

	public void Cleanup() => _viewModel.Cleanup();

	private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
	{
		if (e.PropertyName == nameof(ObjectListViewModel.SelectedItems))
			ShowSelection();
	}

	// Selects the rows that the view model names, unless they are the ones that the user just selected here.
	private void ShowSelection()
	{
		var rows = _viewModel.SelectedItems;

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
			_viewModel.SelectRows([.. ObjectsList.SelectedItems.Cast<ObjectEntry>()]);
	}

	private void ObjectsList_MouseDoubleClick(object sender, MouseButtonEventArgs e)
	{
		if (_viewModel.EditObjectCommand.CanExecute(null))
			_viewModel.EditObjectCommand.Execute(null);
	}
}
