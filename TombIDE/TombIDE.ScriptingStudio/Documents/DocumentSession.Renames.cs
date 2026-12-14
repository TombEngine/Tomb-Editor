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
using TombLib.Scripting.Wpf.Editor;

namespace TombIDE.ScriptingStudio.Documents;

/// <summary>
/// The tabs follow a file that was renamed outside the IDE (parity recheck P5).
/// </summary>
internal sealed partial class DocumentSession
{
	// What a tab held before it was replaced: its place, its state and the position in its text.
	private sealed record TabMemory(EditorGroup Group, int Index, bool IsPinned, bool IsActive, string? EditorId, TextState? Text);

	private sealed record TextState(int Caret, int SelectionStart, int SelectionLength, double VerticalOffset, double HorizontalOffset);

	/// <summary>
	/// Gets or sets a step that a test puts between the opening of the new tabs and the closing of the old ones, where the races of the follow happen (a write of the old path, text typed into
	/// the old tab, a writer that waits for the gate). Never set outside the tests.
	/// </summary>
	internal Func<Task>? FollowCheckpoint { get; set; }

	/// <summary>
	/// Occurs when a user of the gate (a writer of the file of an open document, or the follow) finds it taken and waits for it, for the tests.
	/// </summary>
	internal event EventHandler? RenameGateBusy;

	/// <summary>
	/// Moves the tabs of a file that another program renamed to the new path: the new document is opened first, in the group of the old tab, and then, in one step that waits for nothing, the
	/// text that the old tab holds now is put into the new tab, the old tab is closed, and the new tab takes its place, caret, selection, scroll position, bookmarks and pin. The undo history of
	/// the document starts again: this is an interim solution until the document store can adopt a rename that it did not make with its history.
	/// </summary>
	/// <param name="oldPath">The path the file had.</param>
	/// <param name="newPath">The path the file has now.</param>
	/// <param name="cancellationToken">A token that cancels the open of the new tabs.</param>
	/// <returns>
	/// <see langword="true"/> when the tabs moved. <see langword="false"/> when nothing changed: no tab showed the old file, the new file is not there or is open already, the old path
	/// holds a file again (a write put it there, so the old tab holds the newest text), the document has unsaved text and the new file is not the renamed one (its length or its last
	/// write time differ from the file that the store last read), an editor of the document cannot carry text, or the new tab could not be opened (the user is told then). The old tab
	/// keeps its text in each of these cases, as for a deleted file.
	/// </returns>
	/// <remarks>
	/// <para>
	/// Unsaved text is never lost. The text and the dirty state of the old tab are read in the step that closes it, after the new tab opened, so what the user typed while the file opened
	/// goes along. The follow and the writes of the file of an open document (<see cref="UnderRenameGateAsync{TResult}"/>) take turns; a write that does not use the gate, the autosaver,
	/// is caught by the look at the old path in that last step.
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

		// Every view of the document hands over what it holds, a designer as well as the text views, so the text of the store is the text of the document.
		DocumentViewCoordinatorPublicationResult flushed = await _coordinator.PublishPendingEditsAsync(oldUri, cancellationToken).ConfigureAwait(true);

		// The file that stands at the new path must be the old one when the document has unsaved text.
		if (flushed.Snapshot is not { } snapshot || (snapshot.IsDirty && !IsRenamedFile(snapshot, target)))
			return false;

		EditorTab? active = Layout.ActiveTab;
		List<TabMemory> memories = [.. tabs.Select(tab => Remember(tab, active))];

		// The bookmarks are keyed by the path of the file and the new editor reads them when it opens, so they move first (and move back when the follow does not happen).
		bool bookmarksMoved = _bookmarks.TryRename(oldUri, newUri);

		if (!bookmarksMoved)
			_logger.LogWarning("The bookmarks of {Source} did not follow the file to {Target} and stay behind.", source, target);

		List<EditorTab> opened = [];
		var isDone = false;
		var couldNotOpen = false;

		try
		{
			// The new tabs open as regular tabs that are not shown: a preview tab would replace the old tab at once, and a tab that takes the focus would be typed into before it holds the text
			// of the old one. The old tab keeps the focus until the step that closes it.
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

				// The last hand-over: what was typed into any view since the first one is in the store when the step reads it.
				DocumentViewCoordinatorPublicationResult last = await _coordinator.PublishPendingEditsAsync(oldUri, cancellationToken).ConfigureAwait(true);

				isDone = last.Snapshot is not null && TryMoveTabs(tabs, opened, source, target, oldUri);
			}
		}
		finally
		{
			if (!isDone)
				await RollBackFollowAsync(opened, bookmarksMoved, oldUri, newUri).ConfigureAwait(true);
		}

		if (!isDone)
		{
			_logger.LogWarning("The tabs of {Source} did not move to {Target}, so they stay where they are.", source, target);

			// Only a new file that could not be opened is a failure; a write that put the old path back is the outcome that the follow is built for.
			if (couldNotOpen)
				_ = ReportFollowFailureAsync(source, target);

			return false;
		}

		// The tabs moved, so the close of the old document is not canceled halfway.
		_ = await CloseAsync(oldUri, CancellationToken.None).ConfigureAwait(true);

		History.HandleDocumentRenamed(oldUri, newUri);

		return true;
	}

	// Whether the file at the new path is the one that the store last read for the document: the same length and the same last write time (a rename keeps both).
	private static bool IsRenamedFile(DocumentSnapshot snapshot, string target)
	{
		FileStamp stamp = snapshot.OnDiskStamp;
		var info = new FileInfo(target);

		return stamp.Length == info.Length && stamp.LastWriteTimeUtc == info.LastWriteTimeUtc;
	}

	// The step that does not wait for anything: nothing can be typed between the reading of the old tabs and their closing. The document is followed as a whole: the one text of the store, its
	// dirty state, the bookmarks of the view that shows it and the caret of every view move to the new tabs, and the old tabs close. A tab that the user closed while the new ones opened is
	// left out with its new tab; the others still follow.
	private bool TryMoveTabs(IReadOnlyList<EditorTab> tabs, IReadOnlyList<EditorTab> opened, string source, string target, DocumentUri oldUri)
	{
		// A program that saves may have written the old path while the new tabs opened: its text is the newest, so the old tabs stay.
		if (File.Exists(source))
			return false;

		List<(EditorTab Old, EditorTab New)> pairs = [];

		for (int i = 0; i < tabs.Count; i++)
		{
			if (tabs[i].Group is not null && IdentityPolicy.Comparer.Equals(tabs[i].DocumentUri, oldUri))
				pairs.Add((tabs[i], opened[i]));
			else
				Layout.Remove(opened[i]);
		}

		// Something typed after the last hand-over (a keystroke between it and this step) is not in the store, so the step does not guess: the old tabs stay.
		if (pairs.Count == 0 || pairs.Any(static pair => pair.New.Group is null || EditorOf(pair.Old) is { HasPendingEdits: true }) || !Store.TryGetSnapshot(oldUri, out DocumentSnapshot? snapshot))
			return false;

		ScriptEditorView? carrier = pairs.Select(static pair => GetView(pair.New)).FirstOrDefault(static view => view is not null);
		ScriptEditorView? writer = pairs.Select(static pair => GetView(pair.Old)).FirstOrDefault(static view => view is not null);

		// A document that was clean at the start and was typed into since gets the check of the file too.
		if (snapshot.IsDirty && (carrier is null || !IsRenamedFile(snapshot, target)))
			return false;

		EditorTab? active = Layout.ActiveTab;
		List<TabMemory> current = [.. pairs.Select(pair => Remember(pair.Old, active))];

		if (carrier is not null)
		{
			if (snapshot.IsDirty)
				ReplaceText(carrier, snapshot.Content);

			// The lines that the bookmarks have now: the store holds the lines of the last toggle, and the restore of the new view runs when it runs.
			if (writer is not null)
				carrier.ReplaceBookmarks(writer.BookmarkedLines);
		}

		foreach ((EditorTab old, _) in pairs)
			Layout.Remove(old);

		// The old tabs are gone: a place that cannot be restored must not undo the move, which would take the new tabs with the carried text away too.
		try
		{
			for (int i = 0; i < pairs.Count; i++)
			{
				Restore(pairs[i].New, current[i]);

				// The new tabs were not shown while the old ones were typed into; the one that stands for the shown tab is shown now.
				if (current[i].IsActive)
					Layout.Activate(pairs[i].New);
			}
		}
		catch (Exception exception) when (exception is not OutOfMemoryException)
		{
			_logger.LogWarning(exception, "The place of the tabs of {Source} could not be restored after the move.", source);
		}

		return true;
	}

	// The text of a view becomes the given text by the one edit that changes what differs, so the bookmarks and the other marks that sit in the text outside of it stay where they are.
	private static void ReplaceText(ScriptEditorView view, string text)
	{
		string current = view.Editor.Text;
		int prefix = 0;
		int limit = Math.Min(current.Length, text.Length);

		while (prefix < limit && current[prefix] == text[prefix])
			prefix++;

		int suffix = 0;

		while (suffix < limit - prefix && current[current.Length - 1 - suffix] == text[text.Length - 1 - suffix])
			suffix++;

		view.Editor.Document.Replace(prefix, current.Length - prefix - suffix, text.Substring(prefix, text.Length - prefix - suffix));
	}

	private static TabMemory Remember(EditorTab tab, EditorTab? active)
	{
		TextState? position = GetView(tab) is { } view
			? new TextState(view.Editor.CaretOffset, view.Editor.SelectionStart, view.Editor.SelectionLength, view.Editor.VerticalOffset, view.Editor.HorizontalOffset)
			: null;

		EditorGroup group = tab.Group ?? throw new InvalidOperationException("The tab is in no group.");

		return new TabMemory(group, EditorTabLists.IndexOf(group.Tabs, tab), tab.IsPinned, ReferenceEquals(tab, active), EditorOf(tab)?.EditorId, position);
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

	private async Task RollBackFollowAsync(List<EditorTab> opened, bool bookmarksMoved, DocumentUri oldUri, DocumentUri newUri)
	{
		foreach (EditorTab created in opened)
			Layout.Remove(created);

		// A clean document stays in the store when its last tab goes, so it is closed here: the new path is as free as it was before, and a later follow onto it can happen.
		if (opened.Count > 0 && Layout.FindTab(newUri) is null)
			_ = await CloseAsync(newUri, CancellationToken.None).ConfigureAwait(true);

		if (bookmarksMoved)
			_ = _bookmarks.TryRename(newUri, oldUri);
	}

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
