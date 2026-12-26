using System.Linq;
using System.Windows.Controls;
using TombEditor.Settings;
using TombLib.WPF.Dialogs;

namespace TombEditor.Features.Dialogs.Search;

public partial class SearchWindow : DialogView
{
	public SearchWindow()
	{
		InitializeComponent();
		Loaded += (_, _) => SettingsWindowPlacementStore.Remember(this, Editor.Instance.Settings, "Search");
		Closed += (_, _) =>
		{
			if (DataContext is SearchWindowViewModel vm)
				vm.Dispose();
		};
	}

	private void ResultsGrid_SelectionChanged(object sender, SelectionChangedEventArgs e)
	{
		if (DataContext is SearchWindowViewModel vm && sender is DataGrid grid)
		{
			vm.SelectedRows = [.. grid.SelectedItems.OfType<SearchWindowViewModel.SearchResultRow>()];

			// The selected row of the grid stays the first one, so a further row that is added to the selection is shown from here.
			if (vm.SelectedRows.Count > 1 && e.AddedItems.OfType<SearchWindowViewModel.SearchResultRow>().LastOrDefault() is { } added)
				vm.ShowRow(added);
		}
	}
}
