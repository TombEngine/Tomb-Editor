using Nickelony.CodeKit.Documents;
using Nickelony.CodeKit.Documents.FileSystem;
using Nickelony.Toolkit.EditorGroups;
using Nickelony.Toolkit.LocalPaths;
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
	/// <summary>
	/// Moves the tabs of a file that another program renamed to the new path: the old document is closed and the new one is opened in the same group, active and pinned as the old tab
	/// was. The undo history of the document starts again, because the document store cannot follow a rename that it did not make.
	/// </summary>
	/// <param name="oldPath">The path the file had.</param>
	/// <param name="newPath">The path the file has now.</param>
	/// <param name="cancellationToken">A token that cancels the open of the new tabs.</param>
	/// <returns>
	/// <see langword="true"/> when the tabs moved. <see langword="false"/> when no tab showed the old file, when the new file is not there, or when the document has unsaved text and the new file
	/// is not the one that was renamed (its length or its last write time differ from the file the store last read) or an editor of it cannot carry text: nothing changes then, so the
	/// tab keeps its text, as for a deleted file.
	/// </returns>
	/// <remarks>
	/// Unsaved text is never lost: it is read after the editors published their pending edits, and put into the new tab, which is dirty again.
	/// </remarks>
	public async Task<bool> FollowRenameAsync(string oldPath, string newPath, CancellationToken cancellationToken = default)
	{
		var oldUri = DocumentUri.FromLocalPath(InWorkspaceSpelling(Path.GetFullPath(oldPath)));
		string target = InWorkspaceSpelling(Path.GetFullPath(newPath));
		IReadOnlyList<EditorTab> tabs = Layout.FindTabs(oldUri);

		if (tabs.Count == 0 || !File.Exists(target))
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
		var moves = tabs.Select(tab => (tab.Group, tab.IsPinned, EditorId: EditorOf(tab)?.EditorId, IsActive: ReferenceEquals(tab, active))).ToList();

		foreach (EditorTab tab in tabs)
			Layout.Remove(tab);

		_ = await CloseAsync(oldUri, cancellationToken).ConfigureAwait(true);

		EditorTab? first = null;

		foreach ((EditorGroup group, bool isPinned, string? editorId, bool isActive) in moves)
		{
			EditorGroup? into = Layout.Groups.Contains(group) ? group : null;
			EditorTab? opened = await OpenAsync(target, into, isActive, editorId: editorId, cancellationToken: cancellationToken).ConfigureAwait(true);

			if (opened is null)
				continue;

			first ??= opened;

			if (isPinned)
				Layout.Pin(opened);
		}

		if (unsavedText is not null && GetView(first) is { } view)
			view.Editor.Text = unsavedText;

		History.HandleDocumentRenamed(oldUri, DocumentUri.FromLocalPath(target));

		return true;
	}
}
