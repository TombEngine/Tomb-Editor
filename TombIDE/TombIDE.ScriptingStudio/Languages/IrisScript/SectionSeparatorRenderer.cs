using DarkUI.WPF;
using ICSharpCode.AvalonEdit.Document;
using ICSharpCode.AvalonEdit.Rendering;
using Microsoft.Extensions.Logging;
using Nickelony.CodeKit.LanguageFeatures.Controllers.DocumentSymbols;
using Nickelony.CodeKit.LanguageFeatures.DocumentSymbols;
using Nickelony.Toolkit.AsyncCoordination.Threading;
using Nickelony.Toolkit.AsyncCoordination.Wpf;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using TombLib.Scripting.Wpf.Editor;

namespace TombIDE.ScriptingStudio.Languages.IrisScript;

/// <summary>
/// Draws a thin line, in the border colour of the theme, above each <c>[Section]</c> header of an IrisScript document (parity inventory section 5; plan phase 3 review).
/// </summary>
/// <remarks>
/// <para>
/// The headers are the document symbols of the language that are sections or levels, so the line follows what the editor understands as a header
/// and not a pattern of text (a line that starts with <c>[</c> in a strings section is no header). The symbols are asked for after the text settles
/// (the same pause as the diagnostics), so typing never waits for them; between a change and the answer the old lines stay where they were. The
/// renderer belongs to the UI thread and is removed from the editor with <see cref="Dispose"/>.
/// </para>
/// </remarks>
internal sealed class SectionSeparatorRenderer : IBackgroundRenderer, IDisposable
{
	private static readonly TimeSpan s_settleDelay = TimeSpan.FromMilliseconds(300.0);

	private readonly ScriptEditorView _view;
	private readonly ILogger _logger;
	private readonly DispatcherDebouncer _debouncer;
	private readonly IDisposable _themeSubscription;

	private Pen _pen;

	private CancellationTokenSource? _request;
	private HashSet<int> _headerLines = [];
	private bool _isEnabled;
	private bool _isDisposed;

	/// <summary>
	/// Initializes a new instance of the <see cref="SectionSeparatorRenderer"/> class and adds it to the editor of the view.
	/// </summary>
	/// <param name="view">The editor view.</param>
	/// <param name="isEnabled">Whether the lines are drawn.</param>
	/// <param name="logger">The logger.</param>
	public SectionSeparatorRenderer(ScriptEditorView view, bool isEnabled, ILogger logger)
	{
		_view = view;
		_logger = logger;
		_isEnabled = isEnabled;

		_pen = CreatePen(view);
		_themeSubscription = ThemeTokens.WhenChanged(view, HandleThemeChanged);

		_debouncer = new DispatcherDebouncer(s_settleDelay, UiDispatcher.From(view.Dispatcher));

		view.Editor.TextArea.TextView.BackgroundRenderers.Add(this);
		view.Editor.Document.TextChanged += HandleTextChanged;

		Schedule();
	}

	/// <inheritdoc/>
	public KnownLayer Layer => KnownLayer.Background;

	/// <summary>
	/// Gets the numbers (1-based) of the lines that have a separator above them.
	/// </summary>
	public IReadOnlyCollection<int> HeaderLines => _headerLines;

	/// <summary>
	/// Gets or sets whether the lines are drawn.
	/// </summary>
	public bool IsEnabled
	{
		get => _isEnabled;
		set
		{
			if (_isEnabled == value)
				return;

			_isEnabled = value;
			_view.Editor.TextArea.TextView.InvalidateLayer(Layer);
		}
	}

	/// <summary>
	/// Reads the headers from the document symbols now, without the pause. The answer is applied when it arrives.
	/// </summary>
	/// <returns>A task that completes when the lines are up to date.</returns>
	public async Task RefreshAsync()
	{
		_request?.Cancel();
		_request?.Dispose();

		var request = new CancellationTokenSource();

		_request = request;

		try
		{
			if (_view.Features?.DocumentSymbols is null)
				return;

			// The one request of the session that the other panels share; the answer is that of the text on show.
			DocumentSymbolSnapshot? snapshot = await _view.RefreshSymbolsAsync(request.Token).ConfigureAwait(true);

			// No answer, or an edit that overtook it, keeps the lines as they are.
			if (snapshot is null || request.IsCancellationRequested || _isDisposed)
				return;

			TextDocument document = _view.Editor.Document;
			var lines = new HashSet<int>();

			Collect(snapshot.Symbols, document, lines);

			if (!lines.SetEquals(_headerLines))
			{
				_headerLines = lines;
				_view.Editor.TextArea.TextView.InvalidateLayer(Layer);
			}
		}
		catch (OperationCanceledException)
		{
			// A newer request replaced this one.
		}
		catch (Exception exception) when (exception is not OutOfMemoryException)
		{
			_logger.LogDebug(exception, "The section separators could not read the symbols of the document.");
		}
	}

	/// <summary>
	/// Gets the vertical positions of the lines that are drawn in the visible part of the view, in the coordinates of the text view.
	/// </summary>
	/// <param name="textView">The text view.</param>
	/// <returns>The positions, from the top.</returns>
	public IReadOnlyList<double> GetSeparatorPositions(TextView textView)
	{
		var positions = new List<double>();

		if (!_isEnabled || !textView.VisualLinesValid)
			return positions;

		foreach (VisualLine line in textView.VisualLines)
		{
			if (_headerLines.Contains(line.FirstDocumentLine.LineNumber))
				positions.Add(line.VisualTop - textView.ScrollOffset.Y);
		}

		return positions;
	}

	/// <inheritdoc/>
	public void Draw(TextView textView, DrawingContext drawingContext)
	{
		foreach (double top in GetSeparatorPositions(textView))
		{
			// A half pixel line sits between two pixel rows; the extra half step keeps it crisp.
			double y = Math.Round(top) + 0.25;

			drawingContext.DrawLine(_pen, new Point(0.0, y), new Point(textView.ActualWidth, y));
		}
	}

	/// <inheritdoc/>
	public void Dispose()
	{
		if (_isDisposed)
			return;

		_isDisposed = true;

		_themeSubscription.Dispose();
		_debouncer.Dispose();
		_request?.Cancel();
		_request?.Dispose();

		_view.Editor.Document.TextChanged -= HandleTextChanged;
		_ = _view.Editor.TextArea.TextView.BackgroundRenderers.Remove(this);
	}

	private static void Collect(IReadOnlyList<DocumentSymbol> symbols, TextDocument document, HashSet<int> lines)
	{
		foreach (DocumentSymbol symbol in symbols)
		{
			if (symbol.Kind == DocumentSymbolKind.Section || symbol.Kind == DocumentSymbolKind.Module)
			{
				int offset = symbol.Range?.Offset ?? -1;

				if (offset >= 0 && offset <= document.TextLength)
					_ = lines.Add(document.GetLineByOffset(offset).LineNumber);
			}

			Collect(symbol.Children, document, lines);
		}
	}

	// The line is the border colour of the theme, thin; where no theme is merged (a view that is not in the application) it is the grey that it always was.
	private static Pen CreatePen(ScriptEditorView view)
	{
		Color color = ThemeTokens.Color("Color_Border", view);
		var brush = new SolidColorBrush(color.A == 0 ? Color.FromArgb(0x90, 0x80, 0x80, 0x80) : color);

		brush.Freeze();

		var pen = new Pen(brush, 0.5);

		pen.Freeze();

		return pen;
	}

	private void HandleThemeChanged()
	{
		_pen = CreatePen(_view);
		_view.Editor.TextArea.TextView.InvalidateLayer(Layer);
	}

	private void HandleTextChanged(object? sender, EventArgs e)
		=> Schedule();

	private void Schedule()
		=> _debouncer.Arm(RefreshInBackground);

	private void RefreshInBackground()
		=> _ = RefreshAsync();
}
