using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;

namespace TombIDE.ScriptingStudio.Features.Problems;

/// <summary>
/// The Problems list. The view holds no logic: the view model owns the rows and the navigation; the handler only forwards the double-click.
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

	private void HandleDoubleClick(object sender, MouseButtonEventArgs e)
	{
		// A double-click on a header or the empty part of the grid has no row selected under it.
		if (DataContext is ProblemsViewModel { SelectedRow: { } row } viewModel && e.OriginalSource is DependencyObject source && FindRow(source) is not null)
			viewModel.OpenCommand.Execute(row);
	}

	private static DataGridRow? FindRow(DependencyObject element)
	{
		for (DependencyObject? current = element; current is not null; current = VisualTreeHelper.GetParent(current))
		{
			if (current is DataGridRow row)
				return row;
		}

		return null;
	}
}
