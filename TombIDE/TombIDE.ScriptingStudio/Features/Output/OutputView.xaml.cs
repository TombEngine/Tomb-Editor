using DarkUI.WPF;
using ICSharpCode.AvalonEdit;
using Nickelony.CodeKit.Editor.Wpf.Themes;
using System;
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
	private OutputLine? _pressedLink;
	private Point _pressedPoint;
	private bool _hasDragged;

	/// <summary>
	/// Gets or sets how the place of the pointer is read from a mouse event, in the coordinates of the editor. A test that holds no real pointer replaces it.
	/// </summary>
	internal Func<MouseEventArgs, Point> PointerPosition { get; set; }

	/// <summary>
	/// Gets or sets how the modifier keys are read. A test that holds no real keyboard replaces it.
	/// </summary>
	internal Func<ModifierKeys> Modifiers { get; set; } = static () => Keyboard.Modifiers;

	/// <summary>
	/// Initializes a new instance of the <see cref="OutputView"/> class.
	/// </summary>
	/// <param name="viewModel">The view model.</param>
	public OutputView(OutputViewModel viewModel)
	{
		InitializeComponent();

		_viewModel = viewModel;
		PointerPosition = e => e.GetPosition(Surface);
		DataContext = viewModel;

		EditorSurface.ApplyStyle(Surface);

		_surface = new OutputSurface(Surface, viewModel.Output);

		// A press takes the capture of the mouse for the text area, to select, and the release goes to the element that holds the capture: it never reaches the text view, which is a
		// child of the text area. The text area handles both events, so a click is read on it, after the selection did its part.
		Surface.TextArea.AddHandler(MouseLeftButtonDownEvent, new MouseButtonEventHandler(HandleMouseDown), handledEventsToo: true);
		Surface.TextArea.AddHandler(MouseLeftButtonUpEvent, new MouseButtonEventHandler(HandleMouseUp), handledEventsToo: true);

		// While the button is down the text area holds the capture, so the moves of the drag go to it and not to the text view.
		Surface.TextArea.AddHandler(MouseMoveEvent, new MouseEventHandler(HandleDragMove), handledEventsToo: true);
		Surface.TextArea.TextView.MouseMove += HandleMouseMove;
		Surface.PreviewKeyDown += HandleKeyDown;

		// A weak subscription: the list belongs to a service that outlives the pane, and a pane that is closed and made again must not stay alive through it.
		CollectionChangedEventManager.AddHandler(viewModel.Output.Lines, HandleLinesChanged);

		_ = ThemeTokens.WhenChanged(this, _surface.Refresh, deferred: true);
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

	// A click is a press and a release on the same link, with the pointer still: a drag selects text, a double click selects a word, and Shift or Control extends a selection. The
	// view follows the pointer itself and does not read the selection, because the surface extends it on the release, from the real position of the pointer. A pointer that went
	// past the drag distance of the system since the press made a drag, even if it came back to the link before the release.
	private void HandleMouseDown(object sender, MouseButtonEventArgs e)
	{
		bool isPlainClick = e.ClickCount == 1 && Modifiers() == ModifierKeys.None;

		_pressedLink = isPlainClick ? FindLink(e) : null;
		_pressedPoint = PointerPosition(e);
		_hasDragged = false;
	}

	private void HandleDragMove(object sender, MouseEventArgs e)
	{
		if (_pressedLink is not null && IsDrag(PointerPosition(e)))
			_hasDragged = true;
	}

	private void HandleMouseUp(object sender, MouseButtonEventArgs e)
	{
		OutputLine? pressed = _pressedLink;

		_pressedLink = null;

		if (pressed is null || _hasDragged || IsDrag(PointerPosition(e)) || !ReferenceEquals(FindLink(e), pressed))
			return;

		_viewModel.OpenCommand.Execute(pressed);
	}

	private bool IsDrag(Point released)
		=> Math.Abs(released.X - _pressedPoint.X) >= SystemParameters.MinimumHorizontalDragDistance || Math.Abs(released.Y - _pressedPoint.Y) >= SystemParameters.MinimumVerticalDragDistance;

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
		TextViewPosition? position = Surface.GetPositionFromPoint(PointerPosition(e));

		return position is { } at ? _surface.GetLinkAt(at.Line, at.Column) : null;
	}
}
