using System;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;

namespace TombIDE.ScriptingStudio.Features.FindInFiles;

/// <summary>
/// The Find in Files pane. The view model owns the search; the view moves the keyboard focus to the find box when a command asks, and runs the search on Enter.
/// </summary>
internal sealed partial class FindInFilesView : UserControl, IDisposable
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

		// For the life of the pane, not between a Loaded and an Unloaded: a tab that is behind another one is unloaded, and the request that shows it comes before it is loaded again.
		viewModel.FocusRequested += HandleFocusRequested;
		viewModel.ResultsFocusRequested += HandleResultsFocusRequested;
	}

	/// <summary>
	/// Stops listening to the view model, which outlives the view when the pane is made again.
	/// </summary>
	public void Dispose()
	{
		_viewModel.FocusRequested -= HandleFocusRequested;
		_viewModel.ResultsFocusRequested -= HandleResultsFocusRequested;
	}

	// A Find All of the find widget of an editor lists its results here and puts the keyboard on the first of them, so the arrow keys and Enter walk them.
	private void HandleResultsFocusRequested(object? sender, EventArgs e)
		=> _ = Dispatcher.BeginInvoke(() =>
		{
			if (_viewModel.Results.Rows.Count > 0)
				_viewModel.Results.Select(_viewModel.Results.Rows[0]);

			_ = ResultsView.ListControl.Focus();
		}, DispatcherPriority.Input);

	// The pane can be a tab that was behind another one: its tree is built after the tab is selected, so the focus is taken once the layout ran, after the focus that the dock moves
	// into the pane (the dock queues its own first at the same priority).
	private void HandleFocusRequested(object? sender, EventArgs e)
		=> _ = Dispatcher.BeginInvoke(() =>
		{
			_ = FindBox.Focus();

			FindBox.SelectAll();
		}, DispatcherPriority.Input);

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
