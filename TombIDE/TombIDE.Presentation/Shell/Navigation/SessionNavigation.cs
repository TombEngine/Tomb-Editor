using System;
using System.Collections.Generic;

namespace TombIDE.Presentation.Shell.Navigation;

/// <summary>
/// A token of a place that can tell the line that the place is at now, which the studio that made it keeps up to date through edits.
/// </summary>
public interface IPlaceToken
{
	/// <summary>Gets the one-based line that the place is at now, or the last line that it had when the document is closed.</summary>
	int CurrentLine { get; }
}

/// <summary>
/// A place in a document: the file and the line. Two places in one document within <see cref="SessionNavigation.MergeDistance"/> lines of each other count as one place in the history.
/// </summary>
/// <param name="Document">The path or the name of the document; two documents are the same one when their names are equal without regard to case.</param>
/// <param name="Line">The one-based line when the place was recorded. <see cref="Line"/> answers the line that the place is at now when the token can tell (<see cref="IPlaceToken"/>).</param>
/// <param name="Token">
/// What the studio that made the place keeps to find it again after edits (an anchor in the text), or <see langword="null"/>. The shell never looks inside it; the studio resolves it
/// when the entry is shown again and falls back to the recorded line when the token is no use any more (the document was closed, the studio was made again).
/// </param>
public sealed record NavigationLocation(string Document, int Line, object? Token = null)
{
	private readonly int _line = Line;

	/// <summary>Gets the one-based line of the place: where the anchor of the token is now (what the history shows, "Back to Gameflow.lua:42"), else the line that was recorded.</summary>
	public int Line
	{
		get => Token is IPlaceToken live ? live.CurrentLine : _line;
		init => _line = value;
	}
}

/// <summary>
/// Where a session is: a page of the shell, what the page was asked to show, and the place in the document that it shows.
/// </summary>
/// <param name="PageId">The id of the page (<see cref="Pages.ISessionPageFactory.Id"/>).</param>
/// <param name="Argument">What the page shows (a level, a file), or <see langword="null"/>. The page decides what it means.</param>
/// <param name="Location">The place in a document, for a page that edits documents (the Scripting Studio), or <see langword="null"/>.</param>
public sealed record NavigationEntry(string PageId, string? Argument = null, NavigationLocation? Location = null);

/// <summary>
/// The history of one session (plan step 4.2b, global Back and Forward; design V07b): the places that the user was at, with the current one. Going somewhere new drops what lay forward; the
/// history keeps at most <see cref="Capacity"/> entries and forgets the oldest; a place in the same document within <see cref="MergeDistance"/> lines of the current one replaces it instead of
/// adding an entry; and Back and Forward skip an entry that cannot be shown any more (a deleted file) and forget it.
/// </summary>
public sealed class SessionNavigation
{
	/// <summary>The most entries that the history keeps.</summary>
	public const int Capacity = 50;

	/// <summary>The number of lines within which two places in one document are one place (design V07b: "within 10 lines").</summary>
	public const int MergeDistance = 10;

	private readonly List<NavigationEntry> _entries = [];
	private int _index = -1;

	/// <summary>
	/// Raised after the current entry changed: by <see cref="NavigateTo"/>, <see cref="RecordPlace"/>, <see cref="Refine"/>, <see cref="GoBack"/> or <see cref="GoForward"/>.
	/// </summary>
	public event EventHandler? Changed;

	/// <summary>Gets the current place, or <see langword="null"/> when the session has not been anywhere.</summary>
	public NavigationEntry? Current => _index >= 0 ? _entries[_index] : null;

	/// <summary>Gets the entries, oldest first.</summary>
	public IReadOnlyList<NavigationEntry> Entries => _entries;

	/// <summary>Gets the position of the current entry in <see cref="Entries"/>, or <c>-1</c>.</summary>
	public int Position => _index;

	/// <summary>Gets a value indicating whether there is a place to go back to.</summary>
	public bool CanGoBack => _index > 0;

	/// <summary>Gets a value indicating whether there is a place to go forward to.</summary>
	public bool CanGoForward => _index >= 0 && _index < _entries.Count - 1;

	/// <summary>
	/// Goes to a place. The entries after the current one are dropped. Going to the place that the session is at already changes nothing, and a place in the same document within
	/// <see cref="MergeDistance"/> lines of the current one takes the place of the current entry: the history has one entry for a stay in one part of a document.
	/// </summary>
	/// <param name="entry">The place.</param>
	public void NavigateTo(NavigationEntry entry)
	{
		if (entry == Current)
			return;

		if (_index < _entries.Count - 1)
			_entries.RemoveRange(_index + 1, _entries.Count - _index - 1);

		if (Current is { } current && IsNearby(current, entry))
		{
			_entries[_index] = entry;

			Changed?.Invoke(this, EventArgs.Empty);

			return;
		}

		_entries.Add(entry);

		if (_entries.Count > Capacity)
			_entries.RemoveAt(0);

		_index = _entries.Count - 1;

		Changed?.Invoke(this, EventArgs.Empty);
	}

	/// <summary>
	/// Takes a place that the studio reports. A place that only refines where the session is (the same page, and in the same document within <see cref="MergeDistance"/> lines of the
	/// current entry, or a place for a current entry that has none yet) replaces the current entry and leaves what lies forward alone: the user did not go anywhere. Any other place is a
	/// move, as <see cref="NavigateTo"/>.
	/// </summary>
	/// <param name="entry">The place.</param>
	public void RecordPlace(NavigationEntry entry)
	{
		if (entry == Current)
			return;

		if (Current is { } current && (IsNearby(current, entry) || IsFirstPlaceOfPage(current, entry)))
		{
			_entries[_index] = entry;

			Changed?.Invoke(this, EventArgs.Empty);

			return;
		}

		NavigateTo(entry);
	}

	/// <summary>
	/// Replaces the current entry by the same place as the studio shows it now (the line after edits above it moved the place), without a move: nothing is dropped and nothing is added.
	/// </summary>
	/// <param name="entry">The place as shown.</param>
	public void Refine(NavigationEntry entry)
	{
		if (Current is not { } current || entry == current || current.PageId != entry.PageId)
			return;

		_entries[_index] = entry;

		Changed?.Invoke(this, EventArgs.Empty);
	}

	/// <summary>
	/// Goes back one place.
	/// </summary>
	/// <param name="isAvailable">Tells whether an entry can still be shown; the entries that it refuses (a deleted file) are skipped and forgotten, or <see langword="null"/> to accept all.</param>
	/// <returns>The place that the session is at now, or <see langword="null"/> when there was nothing to go back to.</returns>
	public NavigationEntry? GoBack(Func<NavigationEntry, bool>? isAvailable = null)
		=> Move(-1, isAvailable);

	/// <summary>
	/// Goes forward one place.
	/// </summary>
	/// <param name="isAvailable">Tells whether an entry can still be shown; the entries that it refuses are skipped and forgotten, or <see langword="null"/> to accept all.</param>
	/// <returns>The place that the session is at now, or <see langword="null"/> when there was nothing to go forward to.</returns>
	public NavigationEntry? GoForward(Func<NavigationEntry, bool>? isAvailable = null)
		=> Move(1, isAvailable);

	/// <summary>
	/// Gets the entry that Back goes to, without going.
	/// </summary>
	/// <returns>The entry before the current one, or <see langword="null"/>.</returns>
	public NavigationEntry? PeekBack()
		=> CanGoBack ? _entries[_index - 1] : null;

	/// <summary>
	/// Gets the entry that Forward goes to, without going.
	/// </summary>
	/// <returns>The entry after the current one, or <see langword="null"/>.</returns>
	public NavigationEntry? PeekForward()
		=> CanGoForward ? _entries[_index + 1] : null;

	private static bool IsNearby(NavigationEntry current, NavigationEntry entry)
		=> current.Location is { } here
			&& entry.Location is { } there
			&& current.PageId == entry.PageId
			&& string.Equals(here.Document, there.Document, StringComparison.OrdinalIgnoreCase)
			&& Math.Abs(here.Line - there.Line) <= MergeDistance;

	// The session is on a page that edits documents and nothing said where in a document yet: the first place that the studio reports is where the page already is.
	private static bool IsFirstPlaceOfPage(NavigationEntry current, NavigationEntry entry)
		=> current.Location is null && entry.Location is not null && current.PageId == entry.PageId && current.Argument == entry.Argument;

	private NavigationEntry? Move(int direction, Func<NavigationEntry, bool>? isAvailable)
	{
		int target = _index + direction;

		while (target >= 0 && target < _entries.Count && isAvailable is not null && !isAvailable(_entries[target]))
			target += direction;

		if (target < 0 || target >= _entries.Count)
			return null;

		// What was skipped cannot be shown any more, so it leaves the history.
		if (direction < 0)
		{
			int skipped = _index - 1 - target;

			if (skipped > 0)
				_entries.RemoveRange(target + 1, skipped);

			_index = target;
		}
		else
		{
			int skipped = target - _index - 1;

			if (skipped > 0)
				_entries.RemoveRange(_index + 1, skipped);

			_index++;
		}

		Changed?.Invoke(this, EventArgs.Empty);

		return Current;
	}
}
