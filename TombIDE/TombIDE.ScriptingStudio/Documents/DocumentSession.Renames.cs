using Microsoft.Extensions.Logging;
using Nickelony.CodeKit.Documents;
using Nickelony.CodeKit.Documents.FileSystem;
using Nickelony.CodeKit.Documents.Views.Coordination;
using Nickelony.Toolkit.EditorGroups;
using Nickelony.Toolkit.LocalPaths;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace TombIDE.ScriptingStudio.Documents;

/// <summary>
/// The tabs follow a file that was renamed outside the IDE (parity recheck P5).
/// </summary>
internal sealed partial class DocumentSession
{
	// What a tab held before it was replaced: its place, its state and the position in its text.
	private sealed record TabMemory(EditorGroup Group, int Index, bool IsPinned, bool IsActive, bool IsShown, string? EditorId, TextState? Text);

	private sealed record TextState(int Caret, int SelectionStart, int SelectionLength, double VerticalOffset, double HorizontalOffset);

	// What the step that moves the tabs did.
	private enum FollowStep
	{
		// The tabs moved.
		Moved,

		// Nothing changed, and nothing needs to be said (a write put the old path back, the new file is gone again, no old tab is left to move).
		Stay,

		// An old tab holds unsaved text, so the tabs stay and the user is told.
		Dirty
	}

	/// <summary>
	/// Gets or sets a step that a test puts between the opening of the new tabs and the closing of the old ones, where the races of the follow happen (a write of the old path, text typed into
	/// a tab, a writer that waits for the gate). Never set outside the tests.
	/// </summary>
	internal Func<Task>? FollowCheckpoint { get; set; }

	/// <summary>
	/// Gets or sets a step that a test puts after the last hand-over of the text and just before the step that closes the old tabs, where only a text that no hand-over has seen can still
	/// show (a keystroke after it). Never set outside the tests.
	/// </summary>
	internal Func<Task>? BeforeFollowStep { get; set; }

	/// <summary>
	/// Occurs when a user of the gate (a writer of the file of an open document, or the follow) finds it taken and waits for it, for the tests.
	/// </summary>
	internal event EventHandler? RenameGateBusy;

	/// <summary>
	/// Moves the tabs of a file that another program renamed to the new path, when nothing of the file is unsaved: the new document is opened first, in the groups of the old tabs, and then,
	/// in one step that waits for nothing, the old tabs close and the new tabs take their place, pin, caret and scroll position, and the tab that each group showed.
	/// </summary>
	/// <param name="oldPath">The path the file had.</param>
	/// <param name="newPath">The path the file has now.</param>
	/// <param name="cancellationToken">A token that cancels the open of the new tabs.</param>
	/// <returns>
	/// <see langword="true"/> when the tabs moved. <see langword="false"/> when nothing changed: no tab showed the old file, the new file is not there or is open already, the old path
	/// holds a file again (a write put it there), the new file is gone again, the document has unsaved text, a view could not hand its text over, or the new tab could not be opened (the user is told in these three cases).
	/// The old tabs keep their text, undo history, carets and bookmarks in each of these cases, as for a deleted file.
	/// </returns>
	/// <remarks>
	/// <para>
	/// A document with unsaved text is not followed: moving the text between two sets of views is where text was lost, so it stays in the old tab, which keeps writing to the old path, until
	/// the document store can adopt a rename that it did not make (an upstream candidate). The designers of the document hand their edits over first, so a file that a designer made dirty is
	/// not followed either. The check is made again in the step that closes the old tabs, which waits for nothing, so text typed meanwhile is never dropped. A new tab whose document the user
	/// edited stays open when the follow stops, because it is a real document at the new path.
	/// </para>
	/// <para>
	/// The flush commits a cell of the string table that is still being edited, so its text counts as unsaved. The follow and the writes of the file of an open document
	/// (<see cref="UnderRenameGateAsync{TResult}"/>) take turns; a write that does not use the gate is caught by the look at the old path in the step.
	/// </para>
	/// </remarks>
	public Task<bool> FollowRenameAsync(string oldPath, string newPath, CancellationToken cancellationToken = default)
		=> UnderRenameGateAsync(() => FollowCoreAsync(oldPath, newPath, cancellationToken), cancellationToken);

	private async Task<bool> FollowCoreAsync(string oldPath, string newPath, CancellationToken cancellationToken)
	{
		string source = InWorkspaceSpelling(Path.GetFullPath(oldPath));
		string target = InWorkspaceSpelling(Path.GetFullPath(newPath));
		var oldUri = DocumentUri.FromLocalPath(source);
		var newUri = DocumentUri.FromLocalPath(target);
		IReadOnlyList<EditorTab> tabs = Layout.FindTabs(oldUri);

		if (tabs.Count == 0 || !File.Exists(target) || File.Exists(source) || Store.TryGetSnapshot(newUri, out _) || tabs.Any(static tab => tab.Group is null))
			return false;

		// The flush commits a cell that is still being edited (the window may be in the background, with no keyboard focus) and hands over what every view of the document holds, a designer as
		// well as the text views, so what is unsaved is in the store.
		DocumentViewCoordinatorPublicationResult flushed = await PublishPendingEditsAsync(oldUri, cancellationToken).ConfigureAwait(true);

		if (flushed.Snapshot is null)
		{
			// A hand-over that a canceled token or a document that is gone ended is not a view that holds its text back: nothing is said.
			if (IsHeldBack(oldUri, cancellationToken))
			{
				_logger.LogWarning("The tabs of {Source} did not follow the file to {Target}: the views could not hand their text over ({Outcome}).", source, target, flushed.ViewSynchronization.Outcome);
				_ = ReportFollowFailureAsync(source, target);
			}

			return false;
		}

		if (HoldsUnsavedText(oldUri))
		{
			_logger.LogInformation("The tabs of {Source} stay: the document has unsaved text, and saving writes to the old path.", source);
			_ = ReportFollowFailureAsync(source, target);

			return false;
		}

		EditorTab? active = Layout.ActiveTab;
		List<TabMemory> memories = [.. tabs.Select(tab => Remember(tab, active))];

		// The bookmarks are keyed by the path of the file and the new editor reads them when it opens, so they move first (and move back when the follow does not happen).
		IReadOnlyList<int>? oldBookmarks = _bookmarks.TryLoad(oldUri, out IReadOnlyList<int> stored) ? stored : null;
		bool bookmarksMoved = _bookmarks.TryRename(oldUri, newUri);

		if (!bookmarksMoved)
			_logger.LogWarning("The bookmarks of {Source} did not follow the file to {Target} and stay behind.", source, target);

		List<EditorTab> opened = [];
		FollowStep step = FollowStep.Stay;
		var couldNotOpen = false;

		try
		{
			// The new tabs open as regular tabs that are not shown: a preview tab would replace the old tab at once, and the old tabs stay as they are until the step.
			foreach (TabMemory memory in memories)
			{
				EditorGroup? into = Layout.Groups.Contains(memory.Group) ? memory.Group : null;
				EditorTab? created = await OpenAsync(target, into, activate: false, preview: false, memory.EditorId, cancellationToken).ConfigureAwait(true);

				if (created is null)
				{
					couldNotOpen = true;

					break;
				}

				opened.Add(created);
			}

			if (!couldNotOpen)
			{
				if (FollowCheckpoint is { } checkpoint)
					await checkpoint().ConfigureAwait(true);

				// The last hand-over: what was typed into any view since the first one is in the store when the step looks.
				DocumentViewCoordinatorPublicationResult last = await PublishPendingEditsAsync(oldUri, cancellationToken).ConfigureAwait(true);

				// A new tab that was shown and typed into hands its text over as well, so the step and the rollback see it.
				_ = await PublishPendingEditsAsync(newUri, cancellationToken).ConfigureAwait(true);

				if (BeforeFollowStep is { } beforeStep)
					await beforeStep().ConfigureAwait(true);

				// A view that cannot hand its text over holds text that is not in the store: the tabs stay, and the user is told.
				if (last.Snapshot is null && IsHeldBack(oldUri, cancellationToken))
					_logger.LogWarning("The tabs of {Source} did not follow the file to {Target}: the views could not hand their text over before the step ({Outcome}).", source, target, last.ViewSynchronization.Outcome);

				step = last.Snapshot is null ? (IsHeldBack(oldUri, cancellationToken) ? FollowStep.Dirty : FollowStep.Stay) : TryMoveTabs(tabs, opened, source, target, oldUri, newUri, bookmarksMoved);
			}
		}
		finally
		{
			if (step != FollowStep.Moved)
				await RollBackFollowAsync(opened, bookmarksMoved ? oldBookmarks : null, bookmarksMoved, oldUri, newUri).ConfigureAwait(true);
		}

		if (step != FollowStep.Moved)
		{
			_logger.LogWarning("The tabs of {Source} did not move to {Target}, so they stay where they are.", source, target);

			// A new file that could not be opened, and text that was typed since the follow began, are told; a write that put the old path back is the outcome that the follow is built for.
			if (couldNotOpen || step == FollowStep.Dirty)
				_ = ReportFollowFailureAsync(source, target);

			return false;
		}

		// The tabs moved, so the close of the old document is not canceled halfway.
		_ = await CloseAsync(oldUri, CancellationToken.None).ConfigureAwait(true);

		History.HandleDocumentRenamed(oldUri, newUri);

		return true;
	}

	// Whether the document has text that is not saved: in the store, or in an editor that has not handed it over yet (a keystroke after the last hand-over, a cell that is being edited). The
	// editor half is the one that the step relies on, since nothing awaits between the check and the closing of the tabs.
	private bool HoldsUnsavedText(DocumentUri documentUri)
		=> (Store.TryGetSnapshot(documentUri, out DocumentSnapshot? snapshot) && snapshot.IsDirty) || Layout.FindTabs(documentUri).Any(static tab => EditorOf(tab) is { HasPendingEdits: true });

	// The step that does not wait for anything: nothing can be typed between the look at the old tabs and their closing. The old tabs close and the new ones take their places. A tab that the
	// user closed while the new ones opened is left out with its twin (unless the twin was edited: a modified tab is never closed); the others still follow.
	private FollowStep TryMoveTabs(IReadOnlyList<EditorTab> tabs, IReadOnlyList<EditorTab> opened, string source, string target, DocumentUri oldUri, DocumentUri newUri, bool bookmarksMoved)
	{
		// A program that saves may have written the old path while the new tabs opened: its text is the newest, so the old tabs stay.
		if (File.Exists(source))
			return FollowStep.Stay;

		List<(EditorTab Old, EditorTab New)> pairs = [];

		for (int i = 0; i < tabs.Count; i++)
		{
			if (tabs[i].Group is not null && IdentityPolicy.Comparer.Equals(tabs[i].DocumentUri, oldUri))
				pairs.Add((tabs[i], opened[i]));
			else if (!HoldsUnsavedText(newUri))
				Layout.Remove(opened[i]);
		}

		if (pairs.Count == 0 || pairs.Any(static pair => pair.New.Group is null))
			return FollowStep.Stay;

		// Unsaved text in an old tab (a keystroke after the last hand-over, a designer that made the file dirty) is never moved: the tabs stay, and the user is told.
		if (HoldsUnsavedText(oldUri))
			return FollowStep.Dirty;

		// A bookmark that was toggled on an old tab while the follow ran is stored under the old path (the entry moved before the new tabs opened), and the new tabs did not read it: the tabs stay.
		if (bookmarksMoved && _bookmarks.TryLoad(oldUri, out IReadOnlyList<int> toggled) && toggled.Count > 0)
			return FollowStep.Dirty;

		// The new file went away while the tabs opened: the tabs stay, as they do for a file that was deleted.
		if (!File.Exists(target))
			return FollowStep.Stay;

		EditorTab? active = Layout.ActiveTab;
		List<TabMemory> current = [.. pairs.Select(pair => Remember(pair.Old, active))];

		// A tab of the old document that opened while the new ones did (View Code, View as String Table) is not in the list: nothing is unsaved, so it closes with the others.
		foreach (EditorTab extra in Layout.FindTabs(oldUri).Where(tab => !tabs.Contains(tab)).ToList())
			Layout.Remove(extra);

		foreach ((EditorTab old, _) in pairs)
			Layout.Remove(old);

		// A new tab that the user showed and typed into keeps its own caret and scroll position.
		bool twinEdited = HoldsUnsavedText(newUri);

		// The old tabs are gone: a place that cannot be restored must not undo the move.
		try
		{
			for (int i = 0; i < pairs.Count; i++)
			{
				Restore(pairs[i].New, twinEdited ? current[i] with { Text = null } : current[i]);

				// The tab that was shown in its group is shown again: the active one for the group that had the focus, the others without taking the focus.
				if (current[i].IsActive)
					Layout.Activate(pairs[i].New);
				else if (current[i].IsShown)
					Layout.Select(pairs[i].New);
			}
		}
		catch (Exception exception) when (exception is not OutOfMemoryException)
		{
			_logger.LogWarning(exception, "The place of the tabs of {Source} could not be restored after the move.", source);
		}

		return FollowStep.Moved;
	}

	private static TabMemory Remember(EditorTab tab, EditorTab? active)
	{
		TextState? position = GetView(tab) is { } view
			? new TextState(view.Editor.CaretOffset, view.Editor.SelectionStart, view.Editor.SelectionLength, view.Editor.VerticalOffset, view.Editor.HorizontalOffset)
			: null;

		EditorGroup group = tab.Group ?? throw new InvalidOperationException("The tab is in no group.");

		return new TabMemory(group, EditorTabLists.IndexOf(group.Tabs, tab), tab.IsPinned, ReferenceEquals(tab, active), ReferenceEquals(group.ActiveTab, tab), EditorOf(tab)?.EditorId, position);
	}

	private void Restore(EditorTab created, TabMemory memory)
	{
		// The pin first: it moves the tab to the end of the pinned tabs, and the move then puts it where the old tab stood.
		if (memory.IsPinned)
			Layout.Pin(created);

		if (created.Group is { } placed && ReferenceEquals(placed, memory.Group) && memory.Index >= 0)
			Layout.Move(created, memory.Group, Math.Min(memory.Index, memory.Group.Tabs.Count - 1));

		if (memory.Text is not { } position || GetView(created) is not { } view)
			return;

		int length = view.Editor.Document.TextLength;
		int start = Math.Min(position.SelectionStart, length);

		view.Editor.Select(start, Math.Min(position.SelectionLength, length - start));
		view.Editor.CaretOffset = Math.Min(position.Caret, length);
		view.Editor.ScrollToVerticalOffset(position.VerticalOffset);
		view.Editor.ScrollToHorizontalOffset(position.HorizontalOffset);
	}

	private async Task RollBackFollowAsync(List<EditorTab> opened, IReadOnlyList<int>? oldBookmarks, bool bookmarksMoved, DocumentUri oldUri, DocumentUri newUri)
	{
		// A new tab whose document the user edited is a real document at the new path: it stays, with its own bookmarks, and the old tabs stay too, with the bookmarks that they had. A tab is
		// never closed over unsaved text.
		if (opened.Count > 0 && HoldsUnsavedText(newUri))
		{
			_logger.LogInformation("The new tab of {Document} stays: the document was edited while the follow ran.", newUri);

			// The list from before the follow goes back, unless something was stored under the old path meanwhile (a bookmark that was toggled on an old tab while the follow ran): that is newer.
			if (oldBookmarks is not null && !(_bookmarks.TryLoad(oldUri, out IReadOnlyList<int> written) && written.Count > 0))
				_ = _bookmarks.TrySave(oldUri, oldBookmarks);

			return;
		}

		foreach (EditorTab created in opened)
			Layout.Remove(created);

		// A clean document stays in the store when its last tab goes, so it is closed here: the new path is as free as it was before, and a later follow onto it can happen.
		if (opened.Count > 0 && Layout.FindTab(newUri) is null)
			_ = await CloseAsync(newUri, CancellationToken.None).ConfigureAwait(true);

		// The bookmarks go back to the old path, unless something was stored there while the follow ran (a bookmark toggled on an old tab): that is newer, so the copy under the new path is
		// dropped instead. A rename back would replace the newer entry, or remove it when the new path has none.
		if (bookmarksMoved)
		{
			if (_bookmarks.TryLoad(oldUri, out IReadOnlyList<int> newer) && newer.Count > 0)
				_ = _bookmarks.TryRemove(newUri);
			else
				_ = _bookmarks.TryRename(newUri, oldUri);
		}
	}

	// A publication without a snapshot is a view that holds its text back unless the caller canceled or the document is gone.
	private bool IsHeldBack(DocumentUri documentUri, CancellationToken cancellationToken)
		=> !cancellationToken.IsCancellationRequested && Store.TryGetSnapshot(documentUri, out _);

	private async Task ReportFollowFailureAsync(string source, string target)
	{
		try
		{
			await _prompts.ReportRenameNotFollowedAsync(Path.GetFileName(source), Path.GetFileName(target)).ConfigureAwait(true);
		}
		catch (Exception exception) when (exception is not OutOfMemoryException)
		{
			_logger.LogWarning(exception, "The message about the tabs of {Source} that did not follow the file could not be shown.", source);
		}
	}
}
