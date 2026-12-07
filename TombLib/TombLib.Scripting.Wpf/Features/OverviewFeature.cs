using ICSharpCode.AvalonEdit;
using ICSharpCode.AvalonEdit.Document;
using ICSharpCode.AvalonEdit.Editing;
using Nickelony.CodeKit.Editor.FindReplace;
using Nickelony.CodeKit.Editor.LineStatus;
using Nickelony.CodeKit.Editor.Notifications;
using Nickelony.CodeKit.Editor.Overview;
using Nickelony.CodeKit.Editor.Wpf;
using Nickelony.CodeKit.Editor.Wpf.Overview;
using Nickelony.CodeKit.LanguageFeatures.Controllers.Diagnostics;
using Nickelony.CodeKit.LanguageFeatures.Diagnostics;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace TombLib.Scripting.Wpf.Features;

/// <summary>
/// The code scroll map of one editor: the overview ruler beside the text, with the marks of the diagnostics, the find matches, the selection, the caret line, the
/// bookmarks and the changed lines, and the code minimap in front of it when it is asked for.
/// </summary>
/// <remarks>
/// <para>
/// The colours are the keys of the editor theme: the ruler resolves its own (<c>OverviewRuler*</c>), and the three tracks of this feature name the key of the change marker,
/// the bookmark flag and the selection, which the ruler resolves through itself and repaints on a switch of the theme. Nothing here writes a colour.
/// </para>
/// <para>
/// The ruler maps every track again whenever one of them changes, so the selection, which changes with every mouse move of a drag, tells the ruler once while the dispatcher
/// is idle and only when the lines of the selection differ from those the ruler holds. The lines of the selection are a range that is read as the ruler maps it, not a list
/// of every line.
/// </para>
/// <para>
/// The diagnostics come from the controller of the session, which a rebuilt session replaces, so the view calls <see cref="FollowDiagnostics"/> after each build. The
/// minimap takes the colours of the tokens from the TextMate session of the highlighting, which a new grammar replaces (<see cref="FollowColors"/>).
/// </para>
/// </remarks>
internal sealed class OverviewFeature : IDisposable
{
	// Without a theme (a test, a host that has no resources) a track draws nothing; the ruler paints its own marks from its own keys.
	private static readonly Brush s_fallback = Brushes.Transparent;

	private readonly TextEditor _editor;
	private readonly SelectionLineSource _selection;
	private DiagnosticsController? _diagnostics;
	private bool _isDisposed;

	/// <summary>
	/// Initializes a new instance of the <see cref="OverviewFeature"/> class.
	/// </summary>
	/// <param name="editor">The editor the ruler shows and scrolls.</param>
	/// <param name="findMatches">The controller whose matches the ruler marks.</param>
	/// <param name="changes">The source of the changed lines.</param>
	/// <param name="bookmarks">The source of the bookmarked lines.</param>
	public OverviewFeature(TextEditor editor, FindController findMatches, ILineStatusSource changes, ILineStatusSource bookmarks)
	{
		_editor = editor;
		_selection = new SelectionLineSource(editor);

		Ruler = new OverviewRuler(editor) { FindController = findMatches };

		// The left lane first: the changes, then the bookmarks, then the selection. The ruler resolves each key through itself, so a switch of the theme repaints the track.
		Ruler.AddTrack(changes, EditorResourceKeys.ChangeMarkerMarginMarkerBrush, s_fallback);
		Ruler.AddTrack(bookmarks, EditorResourceKeys.BookmarkMarginIconBrush, s_fallback);
		Ruler.AddTrack(_selection, EditorResourceKeys.EditorSurfaceSelectionBrush, s_fallback);
	}

	/// <summary>
	/// Gets the ruler, which the view places in a column beside the editor.
	/// </summary>
	public OverviewRuler Ruler { get; }

	/// <summary>
	/// Gets the track of the selection, for the tests.
	/// </summary>
	internal ILineStatusSource SelectionTrack => _selection;

	/// <summary>
	/// Shows or hides the ruler and its minimap. While the ruler is shown it is the vertical scroll bar of the editor, so the bar of the editor is hidden (and goes back to its default when the ruler is hidden); the wheel, the keys and the ruler
	/// still scroll, and the horizontal bar is not touched.
	/// </summary>
	/// <param name="shown">Whether the strip is shown.</param>
	/// <param name="minimap">Whether the minimap is drawn in front of the strip; it needs the strip.</param>
	/// <param name="minimapOptions">How the minimap looks and when it shows.</param>
	public void Apply(bool shown, bool minimap, MinimapOptions minimapOptions)
	{
		Ruler.Visibility = shown ? Visibility.Visible : Visibility.Collapsed;

		// The ruler lays its minimap out again when the options are assigned, so an unchanged value is not assigned.
		if (!Ruler.MinimapOptions.Equals(minimapOptions))
			Ruler.MinimapOptions = minimapOptions;

		Ruler.IsMinimapShown = shown && minimap;

		if (shown)
			_editor.VerticalScrollBarVisibility = ScrollBarVisibility.Hidden;
		else
			_editor.ClearValue(TextEditor.VerticalScrollBarVisibilityProperty);
	}

	/// <summary>
	/// Marks the diagnostics of a controller, in place of those of the controller it followed before.
	/// </summary>
	/// <param name="diagnostics">The controller of the session, or <see langword="null"/> when the session has none.</param>
	public void FollowDiagnostics(DiagnosticsController? diagnostics)
	{
		if (ReferenceEquals(diagnostics, _diagnostics))
			return;

		if (_diagnostics is not null)
			_diagnostics.Changed -= HandleDiagnosticsChanged;

		_diagnostics = diagnostics;

		if (diagnostics is not null)
			diagnostics.Changed += HandleDiagnosticsChanged;

		HandleDiagnosticsChanged(this, EventArgs.Empty);
	}

	/// <summary>
	/// Colours the minimap with the tokens of a highlighting session.
	/// </summary>
	/// <param name="colors">The session, or <see langword="null"/> for none: the minimap is then drawn in one colour.</param>
	public void FollowColors(ILineColorSource? colors)
		=> Ruler.ColorSource = colors;

	/// <inheritdoc/>
	public void Dispose()
	{
		if (_isDisposed)
			return;

		_isDisposed = true;

		FollowDiagnostics(null);

		Ruler.ColorSource = null;
		Ruler.FindController = null;
		Ruler.ClearTracks();

		_selection.Dispose();
	}

	private void HandleDiagnosticsChanged(object? sender, EventArgs e)
		=> Ruler.SetDiagnostics(DiagnosticSpanConversion.ToSpans(_diagnostics?.Current ?? []));

	/// <summary>
	/// The lines of the selection of an editor, as a track of the ruler.
	/// </summary>
	/// <remarks>
	/// A drag selection raises the selection event with every mouse move, and the ruler maps all its tracks again for each change this source reports. The source therefore
	/// reports at most once while the dispatcher is idle, and only when the first or the last line differs from the ones it reported last. The lines are answered as a range.
	/// </remarks>
	private sealed class SelectionLineSource : ILineStatusSource, IChangeNotificationSource, IDisposable
	{
		private readonly TextEditor _editor;
		private readonly DeferredAction _notify;

		private LineRange _reported;
		private bool _isDisposed;

		public SelectionLineSource(TextEditor editor)
		{
			_editor = editor;
			_notify = new DeferredAction(editor.Dispatcher, Notify);
			_reported = Read();

			editor.TextArea.SelectionChanged += HandleSelectionChanged;
		}

		public event EventHandler? Changed;

		public IReadOnlyList<int> GetMarkedLineNumbers()
			=> Read();

		public void Dispose()
		{
			_isDisposed = true;

			_notify.Cancel();
			_editor.TextArea.SelectionChanged -= HandleSelectionChanged;
		}

		private LineRange Read()
		{
			TextDocument? document = _editor.Document;
			Selection selection = _editor.TextArea.Selection;

			if (document is null || selection.IsEmpty || document.TextLength == 0)
				return default;

			ISegment segment = selection.SurroundingSegment;
			int start = Math.Min(segment.Offset, document.TextLength);
			int end = Math.Min(segment.EndOffset, document.TextLength);
			int first = document.GetLineByOffset(start).LineNumber;
			DocumentLine lastLine = document.GetLineByOffset(end);
			int last = lastLine.LineNumber;

			// A selection that ends where a line begins (whole lines, picked from their margin) does not touch that line.
			if (end > start && end == lastLine.Offset && last > first)
				last--;

			return new LineRange(first, last);
		}

		private void HandleSelectionChanged(object? sender, EventArgs e)
			=> _notify.Request();

		private void Notify()
		{
			LineRange now = Read();

			if (_isDisposed || now == _reported)
				return;

			_reported = now;

			Changed?.Invoke(this, EventArgs.Empty);
		}
	}

	/// <summary>
	/// The numbers of the lines from the first to the last, which is read as the ruler maps them and holds no list; the default value holds no line.
	/// </summary>
	private readonly record struct LineRange(int First, int Last) : IReadOnlyList<int>
	{
		public int Count => First <= 0 ? 0 : Last - First + 1;

		public int this[int index]
			=> (uint)index < (uint)Count ? First + index : throw new ArgumentOutOfRangeException(nameof(index));

		public IEnumerator<int> GetEnumerator()
		{
			for (int line = First; First > 0 && line <= Last; line++)
				yield return line;
		}

		IEnumerator IEnumerable.GetEnumerator()
			=> GetEnumerator();
	}

	/// <summary>
	/// An action that is asked for many times and runs once, when the dispatcher is idle.
	/// </summary>
	private sealed class DeferredAction(Dispatcher dispatcher, Action action)
	{
		private bool _isPending;
		private bool _isCanceled;

		public void Request()
		{
			if (_isPending || _isCanceled)
				return;

			_isPending = true;

			_ = dispatcher.BeginInvoke(DispatcherPriority.Background, Run);
		}

		public void Cancel()
			=> _isCanceled = true;

		private void Run()
		{
			_isPending = false;

			if (!_isCanceled)
				action();
		}
	}
}
