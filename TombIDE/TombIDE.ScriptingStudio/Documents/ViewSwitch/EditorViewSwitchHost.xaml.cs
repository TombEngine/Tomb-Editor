using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using TombLib.Scripting.Wpf.Editor;

namespace TombIDE.ScriptingStudio.Documents.ViewSwitch;

/// <summary>
/// Holds the text editor of a file that can have a designer, with the strip that leads to the designer. The strip follows the text: a language file is a string table by what it holds,
/// so the host asks again a moment after the text changed, and when it comes into view.
/// </summary>
internal sealed partial class EditorViewSwitchHost : UserControl, IDisposable
{
	// A little longer than the publish delay of the editors, so the document in the store has the text when the host asks.
	private static readonly TimeSpan s_refreshDelay = TimeSpan.FromMilliseconds(450);

	private readonly ScriptEditorView _view;
	private readonly EditorViewSwitchViewModel _viewModel;
	private readonly DispatcherTimer _timer;

	private bool _isDisposed;

	/// <summary>
	/// Initializes a new instance of the <see cref="EditorViewSwitchHost"/> class.
	/// </summary>
	/// <param name="view">The text editor that the host shows.</param>
	/// <param name="viewModel">The view model.</param>
	public EditorViewSwitchHost(ScriptEditorView view, EditorViewSwitchViewModel viewModel)
	{
		InitializeComponent();

		_view = view;
		_viewModel = viewModel;
		DataContext = viewModel;
		Body.Content = view;

		_timer = new DispatcherTimer(DispatcherPriority.Background) { Interval = s_refreshDelay };
		_timer.Tick += HandleTimerTick;

		view.Editor.TextChanged += HandleTextChanged;
		IsVisibleChanged += HandleVisibleChanged;

		viewModel.Refresh();
	}

	/// <summary>
	/// Gets the view model.
	/// </summary>
	public EditorViewSwitchViewModel ViewModel => _viewModel;

	/// <inheritdoc/>
	public void Dispose()
	{
		if (_isDisposed)
			return;

		_isDisposed = true;

		_timer.Stop();
		_timer.Tick -= HandleTimerTick;
		_view.Editor.TextChanged -= HandleTextChanged;
		IsVisibleChanged -= HandleVisibleChanged;
	}

	private void HandleTextChanged(object? sender, EventArgs e)
	{
		// Typing restarts the wait, so the check runs once the text rests.
		_timer.Stop();
		_timer.Start();
	}

	private void HandleTimerTick(object? sender, EventArgs e)
	{
		_timer.Stop();
		_viewModel.Refresh();
	}

	private void HandleVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
	{
		if (IsVisible)
			_viewModel.Refresh();
	}
}
