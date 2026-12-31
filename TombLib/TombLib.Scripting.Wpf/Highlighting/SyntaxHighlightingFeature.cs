using ICSharpCode.AvalonEdit;
using ICSharpCode.AvalonEdit.Document;
using ICSharpCode.AvalonEdit.Rendering;
using Microsoft.Extensions.Logging;
using Nickelony.CodeKit.Editor.Overview;
using Nickelony.CodeKit.TextMate;
using Nickelony.CodeKit.TextMate.Wpf;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Windows.Media;
using System.Windows.Threading;
using TextMateSharp.Grammars;

namespace TombLib.Scripting.Wpf.Highlighting;

/// <summary>
/// The syntax highlighting of one editor: a TextMate session over the grammar of the language, colored by the token theme, and the
/// reveal of a loaded document only after the lines on show are tokenized.
/// </summary>
/// <remarks>
/// <para>
/// The tokenizer works in the background, so a document that was just loaded would show for a few frames as plain text (about 20 ms
/// for a 5k-line script, 50 ms when the caret is restored deep in the file, measured in a benchmark of the TextMate pipeline). The feature hides the editor
/// (opacity zero: layout, focus and input stay) when a large text arrives, and shows it when the tokenizer has reached every line
/// that is on show; a timer shows it after <see cref="RevealTimeout"/> whatever happens, so a grammar that never finishes cannot
/// leave the editor blank. Typing and small edits never hide anything: the colors of the typed letters come with the first frame.
/// </para>
/// <para>
/// The session colors the bottom layer of the text view; the semantic tokens of the language paint over it. A language whose
/// grammar cannot be read gets no session and shows plain text.
/// </para>
/// </remarks>
internal sealed class SyntaxHighlightingFeature : IDisposable
{
	/// <summary>
	/// The size in characters from which an insertion counts as the load of a document and hides the editor until it is colored.
	/// A script of that size tokenizes in a frame or two, so a smaller one has no flash worth hiding.
	/// </summary>
	public const int LoadThreshold = 16 * 1024;

	/// <summary>
	/// How long the editor stays hidden at most.
	/// </summary>
	public static readonly TimeSpan RevealTimeout = TimeSpan.FromMilliseconds(500);

	// A view that is not on screen has no viewport, so the first lines stand for it.
	private const int UnshownViewportLines = 80;

	private readonly TextEditor _editor;
	private readonly ILogger _logger;
	private readonly DispatcherTimer _revealTimer;
	private readonly TimeSpan _revealTimeout;

	private string? _grammarPath;
	private TextMateTokenTheme _tokenTheme = new();
	private TextMateScopeResolver? _hintResolver;
	private TextMateHighlightingSession? _session;
	private TextDocument? _document;
	private bool _isHidden;
	private bool _isRedrawn;
	private int _revealQueued;
	private bool _isDisposed;

	/// <summary>
	/// Initializes a new instance of the <see cref="SyntaxHighlightingFeature"/> class.
	/// </summary>
	/// <param name="editor">The editor to color.</param>
	/// <param name="logger">Receives the reasons that the highlighting does not run or the editor was shown too early.</param>
	/// <param name="revealTimeout">How long the editor stays hidden at most, or <see langword="null"/> for <see cref="RevealTimeout"/>.</param>
	public SyntaxHighlightingFeature(TextEditor editor, ILogger logger, TimeSpan? revealTimeout = null)
	{
		_editor = editor;
		_logger = logger;
		_revealTimeout = revealTimeout ?? RevealTimeout;

		_revealTimer = new DispatcherTimer(DispatcherPriority.Normal, editor.Dispatcher) { Interval = _revealTimeout };
		_revealTimer.Tick += HandleRevealTimeout;

		editor.DocumentChanged += HandleDocumentChanged;
		editor.TextArea.TextView.ScrollOffsetChanged += HandleViewportChanged;

		WatchDocument();
	}

	/// <summary>
	/// Occurs when a session started or stopped, so whoever reads <see cref="Session"/> (the minimap of the overview ruler) takes the new one.
	/// </summary>
	public event EventHandler? SessionChanged;

	/// <summary>
	/// Gets a value indicating whether the tokens of the grammar color the text: the grammar was read and a session runs.
	/// </summary>
	public bool IsHighlighting => _session is not null;

	/// <summary>
	/// Gets the TextMate session, or <see langword="null"/> while the language has no readable grammar.
	/// </summary>
	public TextMateHighlightingSession? Session => _session;

	/// <summary>
	/// Gets a value indicating whether the editor is hidden until the lines on show are tokenized.
	/// </summary>
	public bool IsHidden => _isHidden;

	/// <summary>
	/// Gets or sets a check that replaces the question whether the lines on show are tokenized; a test uses it to keep the tokenizer
	/// from ever answering, so that only the timeout can show the editor.
	/// </summary>
	internal Func<bool>? ViewportTokenizedProbe { get; set; }

	/// <summary>
	/// Gets or sets the token theme that colors the scopes; a new one recolors the text without tokenizing it again.
	/// </summary>
	public TextMateTokenTheme TokenTheme
	{
		get => _tokenTheme;
		set
		{
			_tokenTheme = value;

			// The resolver of the hint colors caches the styles of one theme.
			_hintResolver = null;

			if (_session is not null)
				_session.Theme = value;
		}
	}

	/// <summary>
	/// Starts the highlighting with a grammar file, replacing the grammar that was in use; no path stops the highlighting, which is the
	/// state of a language without a grammar (plain text).
	/// </summary>
	/// <param name="grammarPath">The full path of the grammar file, or <see langword="null"/> for none.</param>
	/// <returns><see langword="true"/> when the grammar was read and the highlighting runs.</returns>
	public bool SetGrammar(string? grammarPath)
	{
		_grammarPath = grammarPath;

		return Restart();
	}

	/// <summary>
	/// Colors a text that is not in the document (a signature, a hint) as the editor colors a line: the TextMate grammar of the language and the token theme in use.
	/// </summary>
	/// <param name="text">The text of one line.</param>
	/// <returns>The colored parts in order; empty while the language has no readable grammar.</returns>
	public IReadOnlyList<ScriptTextColor> Colorize(string text)
	{
		if (_grammarPath is null || ScriptGrammarCache.TryGet(_grammarPath, _logger) is not { } grammar)
			return [];

		// The caret moves often and the status bar asks again each time, so the resolver (which caches the style of every scope sequence) lives as long as the token theme.
		TextMateScopeResolver resolver = _hintResolver ??= CreateHintResolver();
		var colors = new List<ScriptTextColor>();

		foreach (IToken token in grammar.TokenizeLine(text).Tokens)
		{
			int end = Math.Min(token.EndIndex, text.Length);

			if (end > token.StartIndex && resolver.Resolve(token.Scopes).Foreground is { } foreground)
				colors.Add(new ScriptTextColor(token.StartIndex, end - token.StartIndex, Color.FromArgb(foreground.A, foreground.R, foreground.G, foreground.B)));
		}

		return colors;
	}

	/// <summary>
	/// Gets how many resolvers the coloring of hints has made, which a test uses to see that one serves every call of a theme.
	/// </summary>
	internal int HintResolverCount { get; private set; }

	private TextMateScopeResolver CreateHintResolver()
	{
		HintResolverCount++;

		return new TextMateScopeResolver(_tokenTheme, _logger);
	}

	/// <inheritdoc/>
	public void Dispose()
	{
		if (_isDisposed)
			return;

		_isDisposed = true;

		_editor.DocumentChanged -= HandleDocumentChanged;
		_editor.TextArea.TextView.ScrollOffsetChanged -= HandleViewportChanged;
		_revealTimer.Tick -= HandleRevealTimeout;

		StopWatchingDocument();
		StopSession();
		Reveal();
	}

	private bool Restart()
	{
		StopSession();
		Reveal();

		return StartSession();
	}

	private bool StartSession()
	{
		if (_grammarPath is null || _editor.Document is not { } document || ScriptGrammarCache.TryGet(_grammarPath, _logger) is not { } grammar)
			return false;

		_session = TextMateHighlightingSession.Start(_editor.TextArea.TextView, grammar, _tokenTheme, _logger);
		_session.LineColorsChanged += HandleLineColorsChanged;

		// A document that is already large was loaded before the grammar came (a language change of a file).
		if (document.TextLength >= LoadThreshold)
			Hide();

		SessionChanged?.Invoke(this, EventArgs.Empty);

		return true;
	}

	private void StopSession()
	{
		if (_session is null)
			return;

		_session.LineColorsChanged -= HandleLineColorsChanged;
		_session.Dispose();
		_session = null;

		SessionChanged?.Invoke(this, EventArgs.Empty);
	}

	// The session is bound to the document it started with, so a document that the application swaps starts a new session.
	private void HandleDocumentChanged(object? sender, EventArgs e)
	{
		StopWatchingDocument();
		WatchDocument();

		if (_grammarPath is not null)
			Restart();
	}

	private void WatchDocument()
	{
		_document = _editor.Document;

		if (_document is not null)
			_document.Changed += HandleDocumentTextChanged;
	}

	private void StopWatchingDocument()
	{
		if (_document is not null)
			_document.Changed -= HandleDocumentTextChanged;

		_document = null;
	}

	// The load of a document is one big insertion: the document view replaces only the lines that differ, and a new document is
	// all insertion. A paste of that size hides the editor for the same few milliseconds, which is no worse than the flash it hides.
	private void HandleDocumentTextChanged(object? sender, DocumentChangeEventArgs e)
	{
		if (_document is null || _session is null || _isHidden)
			return;

		if (e.InsertionLength >= LoadThreshold && e.InsertionLength * 2 >= _document.TextLength)
			Hide();
	}

	private void Hide()
	{
		if (_isHidden)
			return;

		_isHidden = true;
		_isRedrawn = false;
		_editor.Opacity = 0.0;
		_revealTimer.Start();

		// The tokens may be complete already, and nothing else would ask.
		QueueRevealCheck();
	}

	private void Reveal()
	{
		_revealTimer.Stop();

		if (!_isHidden)
			return;

		_isHidden = false;
		_editor.Opacity = 1.0;
	}

	private void HandleRevealTimeout(object? sender, EventArgs e)
	{
		_logger.LogInformation("The editor was shown before every line on show was tokenized ({Milliseconds} ms).", _revealTimeout.TotalMilliseconds);

		Reveal();
	}

	// The session raises this on the tokenizer thread, so the check runs later on the thread of the editor, after the redraw of the
	// colorizer (normal priority) and the render pass, so the first frame after the reveal already shows the colors.
	private void HandleLineColorsChanged(object? sender, LineColorsChangedEventArgs e)
	{
		if (Volatile.Read(ref _isHidden))
			QueueRevealCheck();
	}

	private void HandleViewportChanged(object? sender, EventArgs e)
	{
		if (_isHidden)
			QueueRevealCheck();
	}

	private void QueueRevealCheck()
	{
		if (Interlocked.Exchange(ref _revealQueued, 1) != 0)
			return;

		_ = _editor.Dispatcher.BeginInvoke(DispatcherPriority.Background, CheckReveal);
	}

	private void CheckReveal()
	{
		Volatile.Write(ref _revealQueued, 0);

		if (_isDisposed || !_isHidden || _session is null)
			return;

		if (!(ViewportTokenizedProbe?.Invoke() ?? IsViewportTokenized(_session)))
			return;

		// The lines on show may have been laid out before their tokens came, and the redraw of the colorizer is queued by the tokenizer
		// thread, so the lines are laid out once more now that the tokens are there; the next pass shows the editor.
		if (!_isRedrawn)
		{
			_isRedrawn = true;
			_editor.TextArea.TextView.Redraw();

			QueueRevealCheck();

			return;
		}

		Reveal();
	}

	private bool IsViewportTokenized(TextMateHighlightingSession session)
	{
		TextView textView = _editor.TextArea.TextView;
		TextDocument document = _editor.Document;

		int first = 1;
		int last = Math.Min(document.LineCount, UnshownViewportLines);

		if (textView.ActualHeight > 0.0)
		{
			first = textView.GetDocumentLineByVisualTop(textView.VerticalOffset)?.LineNumber ?? 1;
			last = textView.GetDocumentLineByVisualTop(textView.VerticalOffset + textView.ActualHeight)?.LineNumber ?? document.LineCount;
		}

		for (int line = first; line <= last; line++)
		{
			if (session.GetLineColors(line - 1) is null)
				return false;
		}

		// The view scrolls to the caret that the application restored in the same pass as the text, and that scroll may not have reached
		// the view yet; the caret line stands for the place the view is going to show.
		return session.GetLineColors(Math.Min(_editor.TextArea.Caret.Line, document.LineCount) - 1) is not null;
	}
}
