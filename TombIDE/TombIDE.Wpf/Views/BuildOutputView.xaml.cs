using System.Collections.Specialized;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using TombIDE.Presentation.LevelManager;

namespace TombIDE.Wpf.Views;

/// <summary>
/// The Output pane of the build (plan step 6.5, design V16). The view model has the lines and the commands; the view only keeps the last line in sight while lines are added.
/// </summary>
public partial class BuildOutputView : UserControl
{
	private INotifyCollectionChanged? _lines;

	/// <summary>
	/// Creates the view.
	/// </summary>
	public BuildOutputView()
	{
		InitializeComponent();

		DataContextChanged += OnDataContextChanged;
		Unloaded += (_, _) => Detach();
		Loaded += (_, _) => Attach();
	}

	private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
	{
		Detach();
		Attach();
	}

	private void Attach()
	{
		if (_lines is not null || DataContext is not BuildOutputViewModel output)
			return;

		_lines = output.Lines;
		_lines.CollectionChanged += OnLinesChanged;
	}

	private void Detach()
	{
		if (_lines is null)
			return;

		_lines.CollectionChanged -= OnLinesChanged;
		_lines = null;
	}

	private void OnLinesChanged(object? sender, NotifyCollectionChangedEventArgs e)
	{
		if (e.Action == NotifyCollectionChangedAction.Add)
			_ = Dispatcher.BeginInvoke(DispatcherPriority.Background, LinesScroll.ScrollToEnd);
	}
}
