using System.ComponentModel;
using System.Windows.Controls;
using System.Windows.Data;

namespace TombIDE.ScriptingStudio.Features.Problems;

/// <summary>
/// The Problems list. The view holds no logic: the view model owns the rows and the navigation.
/// </summary>
internal sealed partial class ProblemsView : UserControl
{
	/// <summary>
	/// Initializes a new instance of the <see cref="ProblemsView"/> class.
	/// </summary>
	/// <param name="viewModel">The view model.</param>
	public ProblemsView(ProblemsViewModel viewModel)
	{
		InitializeComponent();

		DataContext = viewModel;

		// The grouping belongs to the collection view of the grid, which is a new one each time the model replaces its list of rows.
		viewModel.PropertyChanged += (_, e) =>
		{
			if (e.PropertyName is nameof(ProblemsViewModel.Rows) or nameof(ProblemsViewModel.GroupByFile))
				Dispatcher.BeginInvoke(() => ApplyGrouping(viewModel.GroupByFile), System.Windows.Threading.DispatcherPriority.DataBind);

			if (e.PropertyName == nameof(ProblemsViewModel.SearchText) && viewModel.SelectedRow is { } row)
				Grid.ScrollIntoView(row);
		};

		Loaded += (_, _) => ApplyGrouping(viewModel.GroupByFile);
	}

	private void ApplyGrouping(bool group)
	{
		ICollectionView? view = CollectionViewSource.GetDefaultView(Grid.ItemsSource);

		if (view is null)
			return;

		bool isGrouped = view.GroupDescriptions.Count > 0;

		if (group == isGrouped)
			return;

		view.GroupDescriptions.Clear();

		if (group)
			view.GroupDescriptions.Add(new PropertyGroupDescription(nameof(ProblemRow.File)));
	}
}
