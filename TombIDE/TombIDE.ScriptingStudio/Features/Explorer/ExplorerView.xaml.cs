using Nickelony.Toolkit.TreeList.Wpf;
using System.Windows.Controls;

namespace TombIDE.ScriptingStudio.Features.Explorer;

/// <summary>
/// The File Explorer pane. The view model owns the tree; the view hosts the tree list control over its controller and forwards the filter text.
/// </summary>
internal sealed partial class ExplorerView : UserControl
{
	private readonly ExplorerViewModel _viewModel;

	/// <summary>
	/// Initializes a new instance of the <see cref="ExplorerView"/> class.
	/// </summary>
	/// <param name="viewModel">The view model.</param>
	public ExplorerView(ExplorerViewModel viewModel)
	{
		InitializeComponent();

		_viewModel = viewModel;
		DataContext = viewModel;

		Tree.Content = new TreeListView(viewModel.Controller)
		{
			IconGlyphs = static key => key is null ? null : key == "folder" ? "📁" : "📄"
		};
	}

	private void HandleFilterChanged(object sender, TextChangedEventArgs e)
	{
		if (string.IsNullOrEmpty(Filter.Text))
			_viewModel.Controller.ClearFilter();
		else
			_viewModel.Controller.SetFilterText(Filter.Text);
	}
}
