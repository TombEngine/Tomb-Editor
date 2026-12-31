using ICSharpCode.AvalonEdit.Document;
using Microsoft.Extensions.Logging;
using Nickelony.CodeKit.Editor.Navigation;
using Nickelony.CodeKit.Text;
using Nickelony.Toolkit.AsyncCoordination.Threading;
using Nickelony.Toolkit.AsyncCoordination.Wpf;
using Nickelony.Toolkit.EditorGroups;
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Hosting;
using TombLib.Scripting.Wpf.Editor;

namespace TombIDE.ScriptingStudio.Navigation;

/// <summary>
/// The places of the studio for a host that keeps the one navigation history (the shell of the new TombIDE): it reports where the user is when the user makes a significant move, and shows a place
/// again when the host asks for it. A significant move is a tab switch, a jump of the caret (a definition, a search result, a bookmark, a symbol, a line typed in the palette) and every other
/// move of the caret, which the host merges into the entry that it has when the place is within a few lines of it.
/// </summary>
/// <remarks>
/// <para>
/// Each reported place carries a <see cref="PlaceToken"/>: an anchor in the text, so the line that the host shows in its history is still the place after lines were added above it. The token
/// of a document that closes keeps its last line. Moves of the caret wait for the caret to rest (<see cref="Delay"/>); a tab switch and a jump report at once.
/// </para>
/// <para>
/// A studio that has no link to a host does nothing here. This is a project-scoped startup step.
/// </para>
/// </remarks>
internal sealed class StudioPlaces(DocumentSession documents, ProjectScope scope, NavigationService navigation, ILogger<StudioPlaces> logger) : IStudioStartupStep, IDisposable
{
	/// <summary>The time that the caret rests before a move of it is reported.</summary>
	public static readonly TimeSpan Delay = TimeSpan.FromMilliseconds(250);

	// The identity that the tokens of this studio carry. The studio itself is not held by a token: the history of the host outlives the studio.
	private readonly object _owner = new();
	private readonly List<WeakReference<PlaceToken>> _tokens = [];
	private readonly HashSet<ScriptEditorView> _watched = [];

	private DispatcherDebouncer? _debouncer;
	private bool _isStarted;
	private StudioPlace? _last;

	/// <inheritdoc/>
	public StudioStage Stage => StudioStage.Commands;

	/// <inheritdoc/>
	public Task StartAsync(CancellationToken cancellationToken)
	{
		if (scope.ShellLink is null)
			return Task.CompletedTask;

		_isStarted = true;

		documents.ActiveViewChanged += HandleActiveViewChanged;
		documents.ViewOpened += HandleViewOpened;
		documents.ViewClosing += HandleViewClosing;
		navigation.Jumped += HandleJumped;
		scope.HostTabActivated += HandleHostTabActivated;

		foreach (ScriptEditorView view in documents.Views)
			Watch(view);

		return Task.CompletedTask;
	}

	/// <inheritdoc/>
	public void Dispose()
	{
		if (!_isStarted)
			return;

		_isStarted = false;

		documents.ActiveViewChanged -= HandleActiveViewChanged;
		documents.ViewOpened -= HandleViewOpened;
		documents.ViewClosing -= HandleViewClosing;
		navigation.Jumped -= HandleJumped;
		scope.HostTabActivated -= HandleHostTabActivated;

		foreach (ScriptEditorView view in _watched)
			view.Editor.TextArea.Caret.PositionChanged -= HandleCaretPositionChanged;

		_watched.Clear();

		// The places that the host keeps are the lines that they had: they hold neither this studio nor its texts.
		foreach (WeakReference<PlaceToken> reference in _tokens)
		{
			if (reference.TryGetTarget(out PlaceToken? token))
				token.Detach();
		}

		_tokens.Clear();
		_debouncer?.Cancel();
		_debouncer?.Dispose();
	}

	/// <summary>
	/// Reports the place that the user is at now, without waiting for the caret to rest, unless it is the place that was reported last. The host decides what a place is worth: it merges
	/// one that is near the entry it has.
	/// </summary>
	public void ReportNow()
	{
		_debouncer?.Cancel();

		if (scope.ShellLink is not { } link || Capture() is not { } place)
			return;

		// The same line of the same document is the place that the host has; a second token would only be another anchor on it.
		if (_last is { } last && last.Line == place.Line && string.Equals(last.Document, place.Document, StringComparison.OrdinalIgnoreCase))
			return;

		_last = place;

		try
		{
			link.ReportPlace(place);
		}
		catch (Exception exception) when (exception is not OperationCanceledException)
		{
			logger.LogWarning(exception, "The host could not take the place {Document}:{Line}.", place.Document, place.Line);
		}
	}

	/// <summary>
	/// Shows a place that the host kept: opens its document when it is closed and moves to the place that its token marks now, or to its line when the token is no use.
	/// </summary>
	/// <param name="place">The place, as the host kept it.</param>
	/// <param name="cancellationToken">A token that cancels the open of the document.</param>
	/// <returns>The place as it is shown, or <see langword="null"/> when its file is gone.</returns>
	public async Task<StudioPlace?> ShowAsync(StudioPlace place, CancellationToken cancellationToken = default)
	{
		if (!File.Exists(place.Document))
		{
			logger.LogInformation("The place {Document}:{Line} is in a file that no longer exists.", place.Document, place.Line);

			return null;
		}

		// The anchor knows the line after the edits above it; a token that was made by another studio, or that let go of its anchor with its document, has the line it had.
		(int line, int column) = ResolveLine(place);

		EditorTab? tab = await documents.OpenAsync(place.Document, cancellationToken: cancellationToken).ConfigureAwait(true);

		// A newer move of the host replaced this one while the file was opening: it must not show a place that the user has left.
		cancellationToken.ThrowIfCancellationRequested();

		if (DocumentSession.GetView(tab) is not { } view)
		{
			// An editor with no text view (the string table) shows the place itself.
			IStudioEditor? editor = DocumentSession.EditorOf(tab);

			if (editor is null)
				return null;

			_ = editor.Reveal(line - 1, column - 1, true);

			return _last = new StudioPlace(place.Document, line, null);
		}

		TextDocument text = view.Editor.Document;
		int lineNumber = Math.Clamp(line, 1, Math.Max(1, text.LineCount));
		DocumentLine textLine = text.GetLineByNumber(lineNumber);
		int offset = textLine.Offset + Math.Clamp(column - 1, 0, textLine.Length);

		// The editor may have become visible only now, so its layout runs before the place scrolls it.
		view.UpdateLayout();
		view.ShowLocation(new NavigationLocation(view.DocumentUri, offset, new TextRange(offset, 0)));

		// The token that still follows this very text stays the token of the place; any other is replaced by an anchor in the text that is on show.
		PlaceToken token = place.Token is PlaceToken { IsLive: true } live && ReferenceEquals(live.TextDocument, text) && ReferenceEquals(live.Owner, _owner) ? live : Create(place.Document, text, offset);

		// What the caret does next is the place that was shown, which the host has: it is not reported again.
		return _last = new StudioPlace(place.Document, lineNumber, token);
	}

	private (int Line, int Column) ResolveLine(StudioPlace place)
	{
		if (place.Token is PlaceToken token && ReferenceEquals(token.Owner, _owner))
		{
			_ = token.Refresh();

			return (token.Line, token.Column);
		}

		return (Math.Max(1, place.Line), 1);
	}

	private StudioPlace? Capture()
	{
		if (documents.ActiveView is { DocumentUri.LocalPath: { } path } view)
		{
			TextDocument text = view.Editor.Document;
			PlaceToken token = Create(path, text, view.Editor.CaretOffset);

			return new StudioPlace(path, token.Line, token);
		}

		// An editor with no text view (the string table) is a place at the top of its file.
		return documents.Layout.ActiveTab is { DocumentUri.LocalPath: { } file } tab && DocumentSession.EditorOf(tab) is not null ? new StudioPlace(file, 1) : null;
	}

	private PlaceToken Create(string path, TextDocument text, int offset)
	{
		_tokens.RemoveAll(static reference => !reference.TryGetTarget(out _));

		var token = new PlaceToken(_owner, path, text, offset);

		_tokens.Add(new WeakReference<PlaceToken>(token));

		return token;
	}

	private void Watch(ScriptEditorView view)
	{
		if (_watched.Add(view))
			view.Editor.TextArea.Caret.PositionChanged += HandleCaretPositionChanged;
	}

	private void HandleViewOpened(object? sender, DocumentViewEventArgs e)
		=> Watch(e.View);

	// The document goes with its view: the places in it keep the line that they had, and are shown again by opening the file.
	private void HandleViewClosing(object? sender, DocumentViewEventArgs e)
	{
		if (_watched.Remove(e.View))
			e.View.Editor.TextArea.Caret.PositionChanged -= HandleCaretPositionChanged;

		TextDocument text = e.View.Editor.Document;

		if (HasOtherView(e.View, text))
			return;

		foreach (WeakReference<PlaceToken> reference in _tokens)
		{
			if (reference.TryGetTarget(out PlaceToken? token) && ReferenceEquals(token.TextDocument, text))
				token.Detach();
		}
	}

	// Two views of one document share the text: the anchor still follows it while one of them is open.
	private bool HasOtherView(ScriptEditorView closing, TextDocument text)
	{
		foreach (ScriptEditorView view in documents.Views)
		{
			if (!ReferenceEquals(view, closing) && ReferenceEquals(view.Editor.Document, text))
				return true;
		}

		return false;
	}

	private void HandleActiveViewChanged(object? sender, EventArgs e)
		=> ReportNow();

	// The user came back to the studio from another page: the host has no place for this visit yet, so the place that the studio shows is reported again.
	private void HandleHostTabActivated(object? sender, EventArgs e)
	{
		_last = null;

		ReportNow();
	}

	private void HandleJumped(object? sender, EventArgs e)
		=> ReportNow();

	private void HandleCaretPositionChanged(object? sender, EventArgs e)
	{
		_debouncer ??= new DispatcherDebouncer(Delay, UiDispatcher.FromCurrent());
		_debouncer.Arm(ReportNow);
	}
}
