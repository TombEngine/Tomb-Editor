using System.Windows.Controls;
using System.Windows.Input;
using TombIDE.ScriptingStudio.Features.Results;

namespace TombIDE.ScriptingStudio.Features.FindInFiles;

/// <summary>
/// The Find in Files pane. The view model owns the search; the view hosts the results tree and moves the keyboard focus to the find box when a command asks.
/// </summary>
internal sealed partial class FindInFilesView : UserControl
{
	private readonly FindInFilesViewModel _viewModel;

	/// <summary>
	/// Initializes a new instance of the <see cref="FindInFilesView"/> class.
	/// </summary>
	/// <param name="viewModel">The view model.</param>
	public FindInFilesView(FindInFilesViewModel viewModel)
	{
		InitializeComponent();

		_viewModel = viewModel;
		DataContext = viewModel;

		Tree.Content = new ResultTreeView(viewModel.Results, toolbar: null, hasFilter: false, filterTip: null, activatesOnClick: false);

		viewModel.FocusRequested += HandleFocusRequested;
		Unloaded += (_, _) => viewModel.FocusRequested -= HandleFocusRequested;
	}

	private void HandleFocusRequested(object? sender, System.EventArgs e)
	{
		_ = FindBox.Focus();

		FindBox.SelectAll();
	}

	// Enter in the find box runs the search.
	private void HandleFindKeyDown(object sender, KeyEventArgs e)
	{
		if (e.Key == Key.Enter && _viewModel.FindCommand.CanExecute(null))
		{
			_viewModel.FindCommand.Execute(null);
			e.Handled = true;
		}
	}
}
