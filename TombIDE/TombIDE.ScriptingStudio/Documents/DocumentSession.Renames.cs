using Microsoft.Extensions.Logging;
using Nickelony.CodeKit.Documents;
using Nickelony.CodeKit.Documents.FileSystem;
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
	private sealed record TabMemory(EditorGroup Group, int Index, bool IsPinned, bool IsPreview, bool IsActive, string? EditorId, TextPosition? Text);

	private sealed record TextPosition(int Caret, int SelectionStart, int SelectionLength, double VerticalOffset, double HorizontalOffset);

	/// <summary>
	/// Moves the tabs of a file that another program renamed to the new path: the new document is opened first, in the group and at the place of the old tab, with its caret, selection,
	/// scroll position, bookmarks, pin and preview state, and only then the old document is closed. The undo history of the document starts again, because the document store cannot follow a
	/// rename that it did not make.
	/// </summary>
	/// <param name="oldPath">The path the file had.</param>
	/// <param name="newPath">The path the file has now.</param>
	/// <param name="cancellationToken">A token that cancels the open of the new tabs.</param>
	/// <returns>
	/// <see langword="true"/> when the tabs moved. <see langword="false"/> when nothing changed: no tab showed the old file, the new file is not there or is open already, the old path
	/// holds a file again (a save wrote it after the rename, so the tab holds the newest text), the document has unsaved text and the new file is not the renamed one (its length or its
	/// last write time differ from the file that the store last read), an editor of the document cannot carry text, or the new tab could not be opened (the user is told then). The old tab
	/// keeps its text in each of these cases, as for a deleted file.
	/// </returns>
	/// <remarks>
	/// <para>
	/// Unsaved text is never lost: it is read after the editors published their pending edits, put into the new tab, which is dirty again, and the old document is closed only after that.
	/// </para>
	/// <para>
	/// A save of the session runs under the same gate as the follow, so a save that began first finishes first, and the follow then sees the file at the old path and does not move. A save
	/// of the autosaver does not take the gate, so the follow looks at the old path once more just before it closes the old tab.
	/// </para>
	/// </remarks>
	public async Task<bool> FollowRenameAsync(string oldPath, string newPath, CancellationToken cancellationToken = default)
	{
		cancellationToken.ThrowIfCancellationRequested();

		await _renameGate.WaitAsync(cancellationToken).ConfigureAwait(true);

		try
		{
			return await FollowCoreAsync(oldPath, newPath, cancellationToken).ConfigureAwait(true);
		}
		finally
		{
			_ = _renameGate.Release();
		}
	}

	private async Task<bool> FollowCoreAsync(string oldPath, string newPath, CancellationToken cancellationToken)
	{
		string source = InWorkspaceSpelling(Path.GetFullPath(oldPath));
		string target = InWorkspaceSpelling(Path.GetFullPath(newPath));
		var oldUri = DocumentUri.FromLocalPath(source);
		var newUri = DocumentUri.FromLocalPath(target);
		IReadOnlyList<EditorTab> tabs = Layout.FindTabs(oldUri);

		if (tabs.Count == 0 || !File.Exists(target) || File.Exists(source) || Store.TryGetSnapshot(newUri, out _))
			return false;

		foreach (EditorTab tab in tabs)
		{
			if (EditorOf(tab) is { HasPendingEdits: true } && GetView(tab) is { } pending)
				await pending.DocumentView.PublishPendingEditsAsync().ConfigureAwait(true);
		}

		if (!Store.TryGetSnapshot(oldUri, out DocumentSnapshot? snapshot))
			return false;

		string? unsavedText = null;

		if (snapshot.IsDirty)
		{
			// The file that stands at the new path must be the old one: the same length and the same last write time as the file that the store last read.
			FileStamp stamp = snapshot.OnDiskStamp;
			var info = new FileInfo(target);

			if (stamp.Length != info.Length || stamp.LastWriteTimeUtc != info.LastWriteTimeUtc || tabs.Any(static tab => GetView(tab) is null))
				return false;

			unsavedText = snapshot.Content;
		}

		EditorTab? active = Layout.ActiveTab;
		List<(EditorTab Old, TabMemory Memory)> memories = [.. tabs.Select(tab => (tab, Remember(tab, active)))];

		// The bookmarks are keyed by the path of the file and the new editor reads them when it opens, so they move first (and move back when the follow does not happen).
		bool bookmarksMoved = _bookmarks.TryRename(oldUri, newUri);

		if (!bookmarksMoved)
			_logger.LogWarning("The bookmarks of {Source} did not follow the file to {Target} and stay behind.", source, target);

		List<(EditorTab New, TabMemory Memory)> opened = [];
		var isDone = false;

		try
		{
			foreach ((EditorTab _, TabMemory memory) in memories)
			{
				EditorGroup? into = Layout.Groups.Contains(memory.Group) ? memory.Group : null;
				EditorTab? created = await OpenAsync(target, into, memory.IsActive, memory.IsPreview, memory.EditorId, cancellationToken).ConfigureAwait(true);

				if (created is null)
					break;

				opened.Add((created, memory));
			}

			if (opened.Count == memories.Count && unsavedText is not null && GetView(opened[0].New) is { } carrier)
				carrier.Editor.Text = unsavedText;

			// A program that saves may have written the old path again while the new tab opened: its text is the newest, so the old tab stays.
			isDone = opened.Count == memories.Count && !File.Exists(source);
		}
		finally
		{
			if (!isDone)
				RollBackFollow(opened, bookmarksMoved, oldUri, newUri);
		}

		if (!isDone)
		{
			_logger.LogWarning("The tabs of {Source} did not move to {Target}, so they stay where they are.", source, target);

			_ = ReportFollowFailureAsync(source, target);

			return false;
		}

		foreach ((EditorTab old, _) in memories)
			Layout.Remove(old);

		_ = await CloseAsync(oldUri, cancellationToken).ConfigureAwait(true);

		foreach ((EditorTab created, TabMemory memory) in opened)
			Restore(created, memory);

		History.HandleDocumentRenamed(oldUri, newUri);

		return true;
	}

	private static TabMemory Remember(EditorTab tab, EditorTab? active)
	{
		TextPosition? position = GetView(tab) is { } view
			? new TextPosition(view.Editor.CaretOffset, view.Editor.SelectionStart, view.Editor.SelectionLength, view.Editor.VerticalOffset, view.Editor.HorizontalOffset)
			: null;

		return new TabMemory(tab.Group, tab.Group.Tabs.ToList().IndexOf(tab), tab.IsPinned, tab.IsPreview, ReferenceEquals(tab, active), EditorOf(tab)?.EditorId, position);
	}

	private void Restore(EditorTab created, TabMemory memory)
	{
		if (Layout.Groups.Contains(memory.Group) && created.Group.Equals(memory.Group) && memory.Index >= 0)
			Layout.Move(created, memory.Group, Math.Min(memory.Index, memory.Group.Tabs.Count - 1));

		if (memory.IsPinned)
			Layout.Pin(created);

		if (memory.Text is not { } position || GetView(created) is not { } view)
			return;

		int length = view.Editor.Document.TextLength;

		view.Editor.Select(Math.Min(position.SelectionStart, length), Math.Min(position.SelectionLength, Math.Max(0, length - position.SelectionStart)));
		view.Editor.CaretOffset = Math.Min(position.Caret, length);
		view.Editor.ScrollToVerticalOffset(position.VerticalOffset);
		view.Editor.ScrollToHorizontalOffset(position.HorizontalOffset);
	}

	private void RollBackFollow(List<(EditorTab New, TabMemory Memory)> opened, bool bookmarksMoved, DocumentUri oldUri, DocumentUri newUri)
	{
		foreach ((EditorTab created, _) in opened)
			Layout.Remove(created);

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
