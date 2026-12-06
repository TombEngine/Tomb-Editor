using DarkUI.WPF;
using DarkUI.WPF.Theming;
using ICSharpCode.AvalonEdit;
using Nickelony.CodeKit.Editor.Wpf.Themes;
using System.Collections.Specialized;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;

namespace TombIDE.ScriptingStudio.Features.Output;

/// <summary>
/// The Compiler Output pane. The view model owns the lines and the commands; the view keeps the editor surface in step with them, keeps the last line in sight while the scroll
/// lock is off, and forwards a click on a link and Enter on a line that names a place.
/// </summary>
internal sealed partial class OutputView : UserControl
{
	private readonly OutputViewModel _viewModel;
	private readonly OutputSurface _surface;

	private bool _scrollPending;

	/// <summary>
	/// Initializes a new instance of the <see cref="OutputView"/> class.
	/// </summary>
	/// <param name="viewModel">The view model.</param>
	public OutputView(OutputViewModel viewModel)
	{
		InitializeComponent();

		_viewModel = viewModel;
		DataContext = viewModel;

		EditorSurface.ApplyStyle(Surface);

		_surface = new OutputSurface(Surface, viewModel.Output);

		Surface.TextArea.TextView.PreviewMouseLeftButtonUp += HandleMouseUp;
		Surface.TextArea.TextView.MouseMove += HandleMouseMove;
		Surface.PreviewKeyDown += HandleKeyDown;

		viewModel.Output.Lines.CollectionChanged += HandleLinesChanged;

		Loaded += HandleLoaded;
		Unloaded += HandleUnloaded;
	}

	/// <summary>
	/// Gets the read-only editor that shows the output.
	/// </summary>
	public ICSharpCode.AvalonEdit.TextEditor Editor => Surface;

	/// <summary>
	/// Gets the link that a place of the editor shows, as the click would follow it.
	/// </summary>
	/// <param name="lineNumber">The one-based row.</param>
	/// <param name="column">The one-based column.</param>
	/// <returns>The line that holds the link, or <see langword="null"/>.</returns>
	internal OutputLine? GetLinkAt(int lineNumber, int column)
		=> _surface.GetLinkAt(lineNumber, column);

	private void HandleLoaded(object sender, RoutedEventArgs e)
	{
		ThemeManager.ThemeDefinitionChanged -= HandleThemeChanged;
		ThemeManager.ThemeDefinitionChanged += HandleThemeChanged;
	}

	private void HandleUnloaded(object sender, RoutedEventArgs e)
		=> ThemeManager.ThemeDefinitionChanged -= HandleThemeChanged;

	private void HandleThemeChanged(ThemeDefinition theme)
		=> Dispatcher.BeginInvoke(_surface.Refresh);

	private void HandleLinesChanged(object? sender, NotifyCollectionChangedEventArgs e)
	{
		if (!_viewModel.AutoScroll || _scrollPending || e.Action != NotifyCollectionChangedAction.Add)
			return;

		// One scroll after a burst of lines, once the layout knows the new height.
		_scrollPending = true;

		_ = Dispatcher.BeginInvoke(() =>
		{
			_scrollPending = false;

			if (_viewModel.AutoScroll)
				Surface.ScrollToEnd();
		}, DispatcherPriority.Background);
	}

	private void HandleMouseUp(object sender, MouseButtonEventArgs e)
	{
		if (!Surface.TextArea.Selection.IsEmpty || FindLink(e) is not { } line)
			return;

		_viewModel.OpenCommand.Execute(line);
	}

	private void HandleMouseMove(object sender, MouseEventArgs e)
		=> Surface.TextArea.TextView.Cursor = FindLink(e) is null ? null : Cursors.Hand;

	// Enter on the row of the caret follows the link of the row, for the keyboard.
	private void HandleKeyDown(object sender, KeyEventArgs e)
	{
		if (e.Key != Key.Enter)
			return;

		if (_surface.GetLine(Surface.TextArea.Caret.Line) is { HasLink: true } line)
		{
			_viewModel.OpenCommand.Execute(line);
			e.Handled = true;
		}
	}

	private OutputLine? FindLink(MouseEventArgs e)
	{
		TextViewPosition? position = Surface.GetPositionFromPoint(e.GetPosition(Surface));

		return position is { } at ? _surface.GetLinkAt(at.Line, at.Column) : null;
	}
}
