using System;
using System.Collections.Generic;

namespace TombIDE.Presentation.Shell.Navigation;

/// <summary>
/// Where a session is: a page of the shell, and what the page was asked to show.
/// </summary>
/// <param name="PageId">The id of the page (<see cref="Pages.ISessionPageFactory.Id"/>).</param>
/// <param name="Argument">What the page shows (a level, a file), or <see langword="null"/>. The page decides what it means.</param>
public sealed record NavigationEntry(string PageId, string? Argument = null);

/// <summary>
/// The history of one session (plan step 4.2b, global Back and Forward): the places that the user was at, with the current one. Going somewhere new drops what lay forward; the
/// history keeps at most <see cref="Capacity"/> entries and forgets the oldest. The rules of design V07b that are not about the list itself (merging nearby entries) belong to the
/// step that builds the buttons; this class is the list that they work on.
/// </summary>
public sealed class SessionNavigation
{
	/// <summary>The most entries that the history keeps.</summary>
	public const int Capacity = 50;

	private readonly List<NavigationEntry> _entries = [];
	private int _index = -1;

	/// <summary>
	/// Raised after the current entry changed: by <see cref="NavigateTo"/>, <see cref="GoBack"/> or <see cref="GoForward"/>.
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
	/// Goes to a place. The entries after the current one are dropped. Going to the place that the session is at already changes nothing.
	/// </summary>
	/// <param name="entry">The place.</param>
	public void NavigateTo(NavigationEntry entry)
	{
		if (entry == Current)
			return;

		if (_index < _entries.Count - 1)
			_entries.RemoveRange(_index + 1, _entries.Count - _index - 1);

		_entries.Add(entry);

		if (_entries.Count > Capacity)
			_entries.RemoveAt(0);

		_index = _entries.Count - 1;

		Changed?.Invoke(this, EventArgs.Empty);
	}

	/// <summary>
	/// Goes back one place.
	/// </summary>
	/// <returns>The place that the session is at now, or <see langword="null"/> when there was nothing to go back to.</returns>
	public NavigationEntry? GoBack()
	{
		if (!CanGoBack)
			return null;

		_index--;
		Changed?.Invoke(this, EventArgs.Empty);

		return Current;
	}

	/// <summary>
	/// Goes forward one place.
	/// </summary>
	/// <returns>The place that the session is at now, or <see langword="null"/> when there was nothing to go forward to.</returns>
	public NavigationEntry? GoForward()
	{
		if (!CanGoForward)
			return null;

		_index++;
		Changed?.Invoke(this, EventArgs.Empty);

		return Current;
	}
}
