using ICSharpCode.AvalonEdit;
using ICSharpCode.AvalonEdit.Document;
using Nickelony.CodeKit.Editor.FindReplace;
using Nickelony.CodeKit.Editor.LineStatus;
using Nickelony.CodeKit.Editor.Notifications;
using Nickelony.CodeKit.Editor.Overview;
using Nickelony.CodeKit.Editor.Wpf;
using Nickelony.CodeKit.Editor.Wpf.Overview;
using Nickelony.CodeKit.LanguageFeatures.Controllers.Diagnostics;
using Nickelony.CodeKit.LanguageFeatures.Diagnostics;
using Nickelony.Toolkit.Theming.Wpf;
using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;

namespace TombLib.Scripting.Wpf.Features;

/// <summary>
/// The code scroll map of one editor: the overview ruler beside the text, with the marks of the diagnostics, the find matches, the selection, the caret line, the
/// bookmarks and the changed lines, and the code minimap in front of it when it is asked for.
/// </summary>
/// <remarks>
/// <para>
/// The colours are the keys of the editor theme: the ruler resolves its own (<c>OverviewRuler*</c>), and the three tracks of this feature take the colour of the
/// change marker, the bookmark flag and the selection, so a switch of the theme repaints them (the tracks are added again with the new brushes). Nothing here writes a colour.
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

	private readonly SelectionLineSource _selection;
	private readonly ILineStatusSource _changes;
	private readonly ILineStatusSource _bookmarks;
	private readonly ThemeResourceSource<Brush> _changeBrush;
	private readonly ThemeResourceSource<Brush> _bookmarkBrush;
	private readonly ThemeResourceSource<Brush> _selectionBrush;

	private DiagnosticsController? _diagnostics;
	private bool _isDisposed;

	/// <summary>
	/// Initializes a new instance of the <see cref="OverviewFeature"/> class.
	/// </summary>
	/// <param name="owner">The element whose resources give the colours of the tracks.</param>
	/// <param name="editor">The editor the ruler shows and scrolls.</param>
	/// <param name="findMatches">The controller whose matches the ruler marks.</param>
	/// <param name="changes">The source of the changed lines.</param>
	/// <param name="bookmarks">The source of the bookmarked lines.</param>
	public OverviewFeature(FrameworkElement owner, TextEditor editor, FindController findMatches, ILineStatusSource changes, ILineStatusSource bookmarks)
	{
		_changes = changes;
		_bookmarks = bookmarks;
		_selection = new SelectionLineSource(editor);

		Ruler = new OverviewRuler(editor) { FindMatches = findMatches };

		_changeBrush = new ThemeResourceSource<Brush>(owner, EditorResourceKeys.ChangeMarkerMarginMarkerBrush, s_fallback);
		_bookmarkBrush = new ThemeResourceSource<Brush>(owner, EditorResourceKeys.BookmarkMarginIconBrush, s_fallback);
		_selectionBrush = new ThemeResourceSource<Brush>(owner, EditorResourceKeys.EditorSurfaceSelectionBrush, s_fallback);

		_changeBrush.Changed += HandleBrushChanged;
		_bookmarkBrush.Changed += HandleBrushChanged;
		_selectionBrush.Changed += HandleBrushChanged;

		AddTracks();
	}

	/// <summary>
	/// Gets the ruler, which the view places in a column beside the editor.
	/// </summary>
	public OverviewRuler Ruler { get; }

	/// <summary>
	/// Shows or hides the ruler and its minimap.
	/// </summary>
	/// <param name="shown">Whether the strip is shown.</param>
	/// <param name="minimap">Whether the minimap is drawn in front of the strip; it needs the strip.</param>
	public void Apply(bool shown, bool minimap)
	{
		Ruler.Visibility = shown ? Visibility.Visible : Visibility.Collapsed;
		Ruler.IsMinimapShown = shown && minimap;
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

		_changeBrush.Changed -= HandleBrushChanged;
		_bookmarkBrush.Changed -= HandleBrushChanged;
		_selectionBrush.Changed -= HandleBrushChanged;

		FollowDiagnostics(null);

		Ruler.ColorSource = null;
		Ruler.FindMatches = null;
		Ruler.ClearTracks();

		_selection.Dispose();
	}

	private void AddTracks()
	{
		// The left lane first: the changes, then the bookmarks, then the selection.
		Ruler.AddTrack(_changes, _changeBrush.Value);
		Ruler.AddTrack(_bookmarks, _bookmarkBrush.Value);
		Ruler.AddTrack(_selection, _selectionBrush.Value);
	}

	// The ruler takes the brush of a track when the track is added, so a new theme adds the tracks again.
	private void HandleBrushChanged(object? sender, EventArgs e)
	{
		Ruler.ClearTracks();

		AddTracks();
	}

	private void HandleDiagnosticsChanged(object? sender, EventArgs e)
		=> Ruler.ApplyDiagnostics(DiagnosticSegmentConversion.Project(_diagnostics?.Current ?? []));

	/// <summary>
	/// The lines of the selection of an editor, as a track of the ruler.
	/// </summary>
	private sealed class SelectionLineSource : ILineStatusSource, IChangeNotificationSource, IDisposable
	{
		private readonly TextEditor _editor;

		public SelectionLineSource(TextEditor editor)
		{
			_editor = editor;

			editor.TextArea.SelectionChanged += HandleSelectionChanged;
		}

		public event EventHandler? Changed;

		public IReadOnlyList<int> GetMarkedLineNumbers()
		{
			TextDocument? document = _editor.Document;
			ISegment? selection = _editor.TextArea.Selection.IsEmpty ? null : _editor.TextArea.Selection.SurroundingSegment;

			if (document is null || selection is null || document.TextLength == 0)
				return [];

			int first = document.GetLineByOffset(Math.Min(selection.Offset, document.TextLength)).LineNumber;
			int last = document.GetLineByOffset(Math.Min(selection.EndOffset, document.TextLength)).LineNumber;
			var lines = new List<int>(last - first + 1);

			for (int line = first; line <= last; line++)
				lines.Add(line);

			return lines;
		}

		public void Dispose()
			=> _editor.TextArea.SelectionChanged -= HandleSelectionChanged;

		private void HandleSelectionChanged(object? sender, EventArgs e)
			=> Changed?.Invoke(this, EventArgs.Empty);
	}
}
