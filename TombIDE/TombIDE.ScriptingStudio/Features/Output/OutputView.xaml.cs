using System.Collections.Specialized;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace TombIDE.ScriptingStudio.Features.Output;

/// <summary>
/// The Compiler Output pane. The view model owns the lines and the commands; the view only keeps the last line in sight while the scroll lock is off.
/// </summary>
internal sealed partial class OutputView : UserControl
{
	private readonly OutputViewModel _viewModel;

	/// <summary>
	/// Initializes a new instance of the <see cref="OutputView"/> class.
	/// </summary>
	/// <param name="viewModel">The view model.</param>
	public OutputView(OutputViewModel viewModel)
	{
		InitializeComponent();

		_viewModel = viewModel;
		DataContext = viewModel;

		viewModel.Output.Lines.CollectionChanged += HandleLinesChanged;
		Unloaded += (_, _) => viewModel.Output.Lines.CollectionChanged -= HandleLinesChanged;
		Loaded += (_, _) => viewModel.Output.Lines.CollectionChanged += HandleLinesChanged;
	}

	private void HandleLinesChanged(object? sender, NotifyCollectionChangedEventArgs e)
	{
		if (e.Action == NotifyCollectionChangedAction.Add && _viewModel.AutoScroll && Lines.Items.Count > 0)
			Lines.ScrollIntoView(Lines.Items[^1]);
	}

	private void HandleDoubleClick(object sender, MouseButtonEventArgs e)
	{
		if (Lines.SelectedItem is OutputLine line)
			_viewModel.OpenCommand.Execute(line);
	}
}
