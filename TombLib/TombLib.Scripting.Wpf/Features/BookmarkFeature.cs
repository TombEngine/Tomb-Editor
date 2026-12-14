using ICSharpCode.AvalonEdit;
using ICSharpCode.AvalonEdit.Document;
using Microsoft.Extensions.Logging;
using Nickelony.CodeKit.Editor.Bookmarks;
using Nickelony.CodeKit.Editor.LineStatus;
using Nickelony.CodeKit.Editor.Wpf.Bookmarks;
using Nickelony.CodeKit.Text;
using Nickelony.Toolkit.LocalPaths;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace TombLib.Scripting.Wpf.Features;

/// <summary>
/// The bookmarks of one editor: the flag margin, the line anchors that follow the edits, the moves from bookmark to bookmark
/// and the persistence in a store, which the application places (the studio keeps it in the state folder of the project).
/// </summary>
/// <remarks>
/// <para>
/// A view owns one feature for its whole life, because the anchors belong to the text document of the editor and survive the
/// rebuild of the controllers that a rename causes. <see cref="Bind"/> gives it the document it stores under. Every toggle and
/// clear is saved to the store in order and off the UI thread; the stored lines are restored when the document is bound and
/// again when the document view reports the text of the file, because a view that is bound before the document is opened shows
/// no lines to bookmark yet.
/// </para>
/// <para>
/// A restore never saves (a restore into a text that is shorter than the stored lines would drop the stored bookmarks), and a
/// restore that finishes after the user changed a bookmark is dropped, so the edit of the user wins.
/// </para>
/// </remarks>
internal sealed class BookmarkFeature : IDisposable
{
	private readonly TextEditor _editor;
	private readonly BookmarkTracker _tracker;
	private readonly BookmarkMargin _margin;
	private readonly ISavedTextSource _savedText;
	private readonly IBookmarkStore? _store;
	private readonly Func<string, string, Task<bool>>? _confirmAsync;
	private readonly string _clearPrompt;
	private readonly string _clearCaption;
	private readonly ILogger? _logger;

	private DocumentUri? _documentUri;
	private Task _pendingSave = Task.CompletedTask;
	private bool _restoresOnLoad;
	private bool _isDisposed;

	public BookmarkFeature(
		TextEditor editor,
		ISavedTextSource savedText,
		IBookmarkStore? store,
		Func<string, string, Task<bool>>? confirmAsync,
		string clearPrompt,
		string clearCaption,
		ILogger? logger)
	{
		_editor = editor;
		_savedText = savedText;
		_store = store;
		_confirmAsync = confirmAsync;
		_clearPrompt = clearPrompt;
		_clearCaption = clearCaption;
		_logger = logger;

		_tracker = new BookmarkTracker(editor.TextArea);
		_margin = new BookmarkMargin(_tracker);

		// The flags sit left of the line numbers, where a glyph margin is in other editors.
		editor.TextArea.LeftMargins.Insert(0, _margin);

		_tracker.Changed += HandleChanged;
		savedText.SavedTextChanged += HandleSavedTextChanged;
	}

	/// <summary>
	/// Gets the one-based numbers of the bookmarked lines, in ascending order.
	/// </summary>
	public IReadOnlyList<int> Lines => _tracker.GetMarkedLineNumbers();

	/// <summary>
	/// Gets the source of the bookmarked lines, which the overview ruler marks.
	/// </summary>
	public ILineStatusSource Source => _tracker;

	/// <summary>
	/// Gets the margin that draws the flags of the bookmarks.
	/// </summary>
	public BookmarkMargin Margin => _margin;

	/// <summary>
	/// Gets the task of the latest save to the store, which completes when every save so far reached it.
	/// </summary>
	public Task PendingSave => _pendingSave;

	/// <summary>
	/// Gives the feature the document it stores under and restores the stored bookmarks the first time. A call with another
	/// document (a rename) keeps the bookmarks of the editor and stores them under the new document; the application moves the
	/// stored entry of the old document itself, as it does for every closed document.
	/// </summary>
	/// <param name="documentUri">The URI of the document.</param>
	public void Bind(DocumentUri documentUri)
	{
		DocumentUri? previous = _documentUri;

		_documentUri = documentUri;

		if (previous is null)
		{
			// A view that is bound before its document is opened restores again when the text arrives.
			_restoresOnLoad = _savedText.SavedText is null;

			_ = RestoreAsync();

			return;
		}

		if (previous == documentUri)
			return;

		if (_tracker.IsBoundToCurrentDocument)
			_pendingSave = SaveAsync();
		else
			_ = RestoreAsync();
	}

	/// <summary>
	/// Reads the stored bookmarks of the document and puts them on the lines of the text.
	/// </summary>
	/// <returns>A task that completes when the bookmarks were applied or dropped.</returns>
	public async Task RestoreAsync()
	{
		if (_store is null || _documentUri is not { } documentUri || _isDisposed)
			return;

		var observed = new LoadObserver(_store);

		try
		{
			// The tracker waits for the save that is pending, and drops the numbers when the document was swapped or the user toggled or cleared a bookmark meanwhile.
			// It answers false for both that and a failed load, so the observer tells the failure, which is a warning as a failed save is.
			if (!await _tracker.RestoreFromAsync(observed, documentUri).ConfigureAwait(true) && !_isDisposed)
			{
				if (observed.LoadFailed)
					_logger?.LogWarning("The bookmarks of {Document} could not be loaded.", documentUri);
				else
					_logger?.LogDebug("The bookmarks of {Document} were not restored: the text or the bookmarks changed while the load ran.", documentUri);
			}
		}
		catch (Exception exception)
		{
			// The load runs on its own; the editor works without its bookmarks.
			_logger?.LogWarning(exception, "The bookmarks of {Document} could not be restored.", documentUri);
		}
	}

	/// <summary>
	/// Puts the bookmarks on the given lines at once and saves them, instead of what the editor has or what a restore that is still running would bring: the numbers are the ones of the text
	/// that the editor shows now.
	/// </summary>
	/// <param name="lineNumbers">The one-based numbers of the lines.</param>
	public void Replace(IReadOnlyList<int> lineNumbers)
	{
		// The clear counts as a change of the user, so the tracker drops a restore that is still in flight.
		_tracker.ClearBookmarks();
		_tracker.RestoreBookmarks(lineNumbers);

		_pendingSave = SaveAsync();
	}

	/// <summary>
	/// Adds a bookmark to the caret line, or removes the one that is there.
	/// </summary>
	public void Toggle()
		=> _tracker.ToggleBookmark(_editor.CaretOffset);

	/// <summary>
	/// Moves the caret to the end of the next bookmarked line, wrapping to the first one at the end of the document.
	/// </summary>
	/// <returns><see langword="true"/> when the document has a bookmark and the caret moved to it.</returns>
	public bool GoToNext()
		=> MoveTo(_tracker.GetNextBookmarkLine(_editor.CaretOffset));

	/// <summary>
	/// Moves the caret to the end of the previous bookmarked line, wrapping to the last one at the start of the document.
	/// </summary>
	/// <returns><see langword="true"/> when the document has a bookmark and the caret moved to it.</returns>
	public bool GoToPrevious()
		=> MoveTo(_tracker.GetPreviousBookmarkLine(_editor.CaretOffset));

	/// <summary>
	/// Asks the user whether to clear the bookmarks, through the confirmation the application supplied, and clears them when the
	/// answer is yes. Without a confirmation nothing is cleared, because the command never opens a dialog itself.
	/// </summary>
	/// <returns><see langword="true"/> when the bookmarks were cleared.</returns>
	public async Task<bool> ClearAsync()
	{
		if (_confirmAsync is null || !await _confirmAsync(_clearPrompt, _clearCaption).ConfigureAwait(true) || _isDisposed)
			return false;

		_tracker.ClearBookmarks();

		return true;
	}

	/// <inheritdoc/>
	public void Dispose()
	{
		if (_isDisposed)
			return;

		_isDisposed = true;

		_savedText.SavedTextChanged -= HandleSavedTextChanged;
		_tracker.Changed -= HandleChanged;
		_editor.TextArea.LeftMargins.Remove(_margin);
		_tracker.Dispose();
	}

	private bool MoveTo(DocumentLine? line)
	{
		if (line is null)
			return false;

		_editor.CaretOffset = line.EndOffset;
		_editor.ScrollToLine(line.LineNumber);

		return true;
	}

	private void HandleChanged(object? sender, EventArgs e)
	{
		// A restore raises the change too, and what it brought is in the store already.
		if (_tracker.IsRestoring)
			return;

		_pendingSave = SaveAsync();
	}

	// The first text that the document view reports for a view that was bound before its document opened.
	private void HandleSavedTextChanged(object? sender, EventArgs e)
	{
		if (!_restoresOnLoad || _savedText.SavedText is null)
			return;

		_restoresOnLoad = false;

		_ = RestoreAsync();
	}

	private async Task SaveAsync()
	{
		if (_store is null || _documentUri is not { } documentUri || _isDisposed || !_tracker.IsBoundToCurrentDocument)
			return;

		try
		{
			if (!await _tracker.SaveToAsync(_store, documentUri).ConfigureAwait(true))
				_logger?.LogWarning("The bookmarks of {Document} were not saved.", documentUri);
		}
		catch (Exception exception)
		{
			// A save runs on its own after the toggle of the user; a store that fails must not fail the editor.
			_logger?.LogWarning(exception, "The bookmarks of {Document} could not be saved.", documentUri);
		}
	}

	// Passes every call to the store and remembers whether the load failed, which the tracker's own answer does not tell from a restore that was overtaken. It serves RestoreFromAsync only: the
	// other default members of the interface would run over the forwarded members, not over the overrides of the inner store, so the saves of the feature go to the store itself.
	private sealed class LoadObserver(IBookmarkStore inner) : IBookmarkStore
	{
		public bool LoadFailed { get; private set; }

		public bool TrySave(DocumentUri documentUri, IReadOnlyList<int> bookmarkLineNumbers)
			=> inner.TrySave(documentUri, bookmarkLineNumbers);

		public bool TryLoad(DocumentUri documentUri, out IReadOnlyList<int> bookmarkLineNumbers)
			=> inner.TryLoad(documentUri, out bookmarkLineNumbers);

		public bool TryRename(DocumentUri oldDocumentUri, DocumentUri newDocumentUri)
			=> inner.TryRename(oldDocumentUri, newDocumentUri);

		public async Task<BookmarkLoadResult> LoadAsync(DocumentUri documentUri, CancellationToken cancellationToken = default)
		{
			BookmarkLoadResult result = await inner.LoadAsync(documentUri, cancellationToken).ConfigureAwait(false);

			LoadFailed = !result.Succeeded;

			return result;
		}
	}
}
