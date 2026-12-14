using Microsoft.Extensions.Logging;
using Nickelony.CodeKit.Documents;
using Nickelony.CodeKit.Documents.Drafts;
using Nickelony.CodeKit.Documents.Views.Drafts;
using Nickelony.Toolkit.AsyncCoordination.Threading;
using Nickelony.Toolkit.LocalPaths;
using Nickelony.Toolkit.WorkspaceState;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.ScriptingStudio.Hosting;
using TombIDE.ScriptingStudio.State;

namespace TombIDE.ScriptingStudio.Documents;

/// <summary>
/// Keeps the unsaved text of the open documents as drafts, so a crash loses at most the typing of the last quiet period, and puts them back when the project opens again (plan T36).
/// </summary>
/// <remarks>
/// <para>
/// Restore is silent, as in VS Code's hot exit: each draft is applied to its document, which opens in a tab dirty with the draft text, with no
/// prompt and no message in the status bar (owner, 2026-11-22). A draft whose file changed on disk since it was typed still opens dirty, and the
/// external-change prompt of <see cref="DocumentReloadService"/> decides what wins; a draft that equals the file on disk is stale and goes; a draft that cannot be restored (the file is
/// gone, outside the project) is left on disk and logged, never deleted.
/// </para>
/// <para>
/// The drafts live in the user data of the application, one folder for each project (<c>CreateInUserData</c> of the workspace state store names it by
/// a hash of the project root), never in <c>.tide</c>. A draft is deleted when the document is saved or returns to its saved text (the
/// synchronizer), and when the user drops the text on purpose (the answer "don't save", a revert): <see cref="DocumentSession.TextDropped"/>. A normal
/// stop writes what is pending and keeps the drafts of documents that are still unsaved, so the next start restores them.
/// </para>
/// <para>
/// A startup step that runs after the session restore (the saved tabs are open and arranged), and a stop step.
/// </para>
/// </remarks>
internal sealed class DocumentDraftService(
	DocumentSession documents,
	IScriptingStudioProjectSource source,
	ProjectStateService state,
	StudioDocumentOptions options,
	DocumentReloadService reload,
	IUiDispatcher dispatcher,
	ILogger<DocumentDraftService> logger) : IStudioStartupStep, IStudioStopStep, IDisposable, IAsyncDisposable
{
	private DocumentDraftStore? _store;
	private DocumentDraftSynchronizer? _synchronizer;

	/// <summary>
	/// Gets the folder of the drafts of this project, or <see langword="null"/> before the studio started.
	/// </summary>
	public string? Folder => _store is null ? null : GetFolder();

	/// <inheritdoc/>
	public StudioStage Stage => StudioStage.Drafts;

	/// <inheritdoc/>
	public async Task StartAsync(CancellationToken cancellationToken)
	{
		_store = new DocumentDraftStore(documents.Store, GetFolder());

		// The synchronizer runs from here on, so the documents the restore opens are written again (and their old files replaced) before the old
		// drafts are deleted.
		_synchronizer = new DocumentDraftSynchronizer(
			documents.Coordinator,
			_store,
			dispatcher,
			new DocumentDraftSynchronizerOptions { WriteDelay = options.DraftDelay });

		_synchronizer.DraftFailed += HandleDraftFailed;
		documents.TextDropped += HandleTextDropped;

		await RestoreAsync(_store, _synchronizer, cancellationToken).ConfigureAwait(true);
	}

	/// <inheritdoc/>
	public async Task StopAsync(CancellationToken cancellationToken)
	{
		documents.TextDropped -= HandleTextDropped;

		if (_synchronizer is null)
			return;

		_synchronizer.DraftFailed -= HandleDraftFailed;

		try
		{
			// The pending drafts are written now (an open cell of a designer is committed first, so its text is in the draft); the drafts of the documents that are still unsaved stay for the next start.
			await documents.PublishAllPendingEditsAsync(CancellationToken.None).ConfigureAwait(true);
			await _synchronizer.FlushAsync(CancellationToken.None).ConfigureAwait(true);
		}
		catch (Exception exception) when (exception is not OutOfMemoryException)
		{
			logger.LogWarning(exception, "The drafts could not be written when the studio stopped.");
		}

		_synchronizer.Dispose();
		_synchronizer = null;
	}

	/// <inheritdoc/>
	public void Dispose()
	{
		// Idempotent: the scope disposes the instance once for every service that names it. The synchronous disposal drops the writes that still wait for their quiet period (the
		// library does not flush inside Dispose, which would block on the store); a disposal that must keep them is DisposeAsync, and a normal stop flushes first.
		documents.TextDropped -= HandleTextDropped;
		_synchronizer?.Dispose();
		_synchronizer = null;
	}

	/// <summary>
	/// Writes the pending drafts before the synchronizer goes, for a disposal that ran no stop step: the writes that the synchronizer started are not left running on the pool behind
	/// the disposal (a test deletes the folder that holds them).
	/// </summary>
	/// <returns>A task that completes when the drafts are written.</returns>
	public async ValueTask DisposeAsync()
	{
		documents.TextDropped -= HandleTextDropped;

		if (_synchronizer is not { } synchronizer)
			return;

		_synchronizer = null;
		synchronizer.DraftFailed -= HandleDraftFailed;

		try
		{
			await documents.PublishAllPendingEditsAsync(CancellationToken.None).ConfigureAwait(true);
			await synchronizer.FlushAsync(CancellationToken.None).ConfigureAwait(true);
		}
		catch (Exception exception) when (exception is not OutOfMemoryException)
		{
			logger.LogWarning(exception, "The drafts could not be written when the studio was disposed.");
		}

		synchronizer.Dispose();
	}

	private string GetFolder()
		=> WorkspaceStateStore.CreateInUserData(source.ProjectRoot, options.DraftsFolder, documents.IdentityPolicy.DefaultPathComparison).StateFolderPath;

	private async Task RestoreAsync(DocumentDraftStore store, DocumentDraftSynchronizer synchronizer, CancellationToken cancellationToken)
	{
		DocumentDraftReadResult found = await store.ReadAllAsync(cancellationToken).ConfigureAwait(true);

		foreach (string unreadable in found.UnreadableFilePaths)
			logger.LogWarning("The draft file {Path} could not be read; it is left where it is.", unreadable);

		// A draft over a file that changed since it was typed still comes back as unsaved text; the library checks the replacement and the views that block it.
		var restorer = new DocumentDraftRestorer(documents.Coordinator, new DocumentDraftRestorerOptions { OpenOptions = documents.OpenOptions, RestoreOverChangedFile = true });
		var obsolete = new List<ObsoleteDraft>();
		var restoredBy = new Dictionary<DocumentUri, RestoredDraft>(documents.IdentityPolicy.Comparer);
		int restored = 0;

		// The text comes back under the spelling that the tab of the file has (the workspace one), whatever spelling the draft was typed under. The flush below writes the restored document under that
		// spelling: the store removes the earlier-named drafts of that document itself, and a draft of a spelling that the identity policy keeps apart has a file of its own, which goes after the flush.
		DocumentUri?[] targets = [.. found.Drafts.Select(draft => draft.DocumentUri.LocalPath is { } local ? DocumentUri.FromLocalPath(documents.InWorkspaceSpelling(local)) : null)];
		HashSet<int> leftAlone = FindLeftAlone(found.Drafts, targets);

		for (int index = 0; index < found.Drafts.Count; index++)
		{
			DocumentDraft draft = found.Drafts[index];

			cancellationToken.ThrowIfCancellationRequested();

			if (targets[index] is not { } target || target.LocalPath is not { } path)
			{
				logger.LogWarning("The draft of {Document} belongs to a document with no file, so it cannot be restored; it is left where it is.", draft.DocumentUri);

				continue;
			}

			if (leftAlone.Contains(index))
				continue;

			DocumentDraft restoring = draft with { DocumentUri = target };

			// The drafts folder is private to this project, but the script folder may have moved since the draft was typed.
			if (!state.IsAllowed(path))
			{
				logger.LogWarning("The draft of {Path} is outside the project, so it is not restored; it is left where it is.", path);

				continue;
			}

			DocumentDraftRestoreResult result = await restorer.RestoreAsync(restoring, cancellationToken).ConfigureAwait(true);

			switch (result.Outcome)
			{
				case DocumentDraftRestoreOutcome.Restored:
					restored++;
					restoredBy[restoring.DocumentUri] = new RestoredDraft(draft.DocumentUri, draft.Content);

					ReplaceDraft(obsolete, draft, restoring.DocumentUri);

					await documents.OpenAsync(path, activate: false, cancellationToken: cancellationToken).ConfigureAwait(true);
					break;

				// The file changed on disk since the draft was typed. The text the user typed still comes back as unsaved text; saving it later meets the
				// changed file as a conflict, and the external-change prompt decides.
				case DocumentDraftRestoreOutcome.RestoredOverChangedFile:
					restored++;
					restoredBy[restoring.DocumentUri] = new RestoredDraft(draft.DocumentUri, draft.Content);

					await documents.OpenAsync(path, activate: false, cancellationToken: cancellationToken).ConfigureAwait(true);
					logger.LogInformation("The draft of {Path} was restored over a file that changed on disk since it was typed.", path);

					// The user decides which text wins. The question is not awaited: it must not hold up the start of the studio.
					_ = reload.ResolveRestoredDraftAsync(restoring.DocumentUri);

					ReplaceDraft(obsolete, draft, restoring.DocumentUri);
					break;

				// What was typed was saved already (a crash between the save and the deletion of the draft); no draft takes its place.
				case DocumentDraftRestoreOutcome.AlreadySaved:
					obsolete.Add(new ObsoleteDraft(draft.DocumentUri, Replacement: null, Content: null));
					break;

				// A second draft of a file that this loop restored already (the same file typed under another spelling), with the same text (drafts with other text never get here: see
				// FindLeftAlone), is stale.
				case DocumentDraftRestoreOutcome.UnsavedChanges when restoredBy.TryGetValue(restoring.DocumentUri, out RestoredDraft? first) && string.Equals(first.Content, draft.Content, StringComparison.Ordinal):
					ReplaceDraft(obsolete, draft, restoring.DocumentUri);

					logger.LogInformation("The draft {Draft} of {Path} holds the text that the draft {Restored} restored, so it is stale.", draft.DocumentUri, path, first.Source);
					break;

				default:
					logger.LogWarning("The draft of {Path} could not be restored ({Outcome}); it is left where it is.", path, result.Outcome);
					break;
			}
		}

		// The drafts of the restored documents are written again before the old ones go, so a crash in between loses nothing.
		await synchronizer.FlushAsync(cancellationToken).ConfigureAwait(true);

		await DeleteObsoleteAsync(store, obsolete, cancellationToken).ConfigureAwait(true);

		if (restored > 0)
			logger.LogInformation("{Count} unsaved document(s) were restored from drafts.", restored);
	}

	// A draft of a spelling that the identity policy keeps apart from the one of the workspace (the real path of a folder that the workspace spells through a junction) has a file of its own, which
	// the write of the restored document leaves, so it goes once that write is read back. A draft of a spelling that the policy takes for the same document (another letter case) shares the file
	// of the restored one: the store removes the earlier-named drafts of the document when it writes, so nothing is made obsolete for it.
	private void ReplaceDraft(List<ObsoleteDraft> obsolete, DocumentDraft draft, DocumentUri replacement)
	{
		if (!documents.IdentityPolicy.Comparer.Equals(draft.DocumentUri, replacement))
			obsolete.Add(new ObsoleteDraft(draft.DocumentUri, replacement, draft.Content));
	}

	// Several drafts that one file has under several spellings are restored into one document, and the flush that follows the restore writes it under the spelling of the workspace. Drafts with the
	// same text are one text and the extra ones go (see the restore loop). When the texts differ, only one draft is restored: a draft of the document itself (a spelling that the identity policy takes
	// for the one of the workspace: its file is the one that the write replaces, and the store keeps one draft for the document, so the text of the others goes with it), the newest of those, or
	// else the newest of the spellings that the policy keeps apart (its file is a new one, so nothing is overwritten). A draft that the identity policy keeps apart from the chosen one is left alone,
	// and never made obsolete, so it stays on disk; one that the policy takes for the chosen draft's own document goes when the draft of that document is written or deleted (the store removes
	// its earlier-named files then), and it is older than the chosen one. Returns the indexes of the drafts to leave alone.
	private HashSet<int> FindLeftAlone(IReadOnlyList<DocumentDraft> drafts, IReadOnlyList<DocumentUri?> targets)
	{
		Dictionary<DocumentUri, List<int>> groups = new(documents.IdentityPolicy.Comparer);

		for (int index = 0; index < drafts.Count; index++)
		{
			if (targets[index] is not { } target)
				continue;

			if (!groups.TryGetValue(target, out List<int>? members))
				groups[target] = members = [];

			members.Add(index);
		}

		HashSet<int> leftAlone = [];

		foreach ((DocumentUri target, List<int> members) in groups)
		{
			if (members.TrueForAll(member => string.Equals(drafts[member].Content, drafts[members[0]].Content, StringComparison.Ordinal)))
				continue;

			List<int> ofTheDocument = members.FindAll(member => documents.IdentityPolicy.Comparer.Equals(drafts[member].DocumentUri, target));
			int chosen = (ofTheDocument.Count > 0 ? ofTheDocument : members).MaxBy(member => drafts[member].WrittenAt);

			foreach (int index in members.Where(member => member != chosen))
			{
				_ = leftAlone.Add(index);

				logger.LogWarning(
					"The drafts {Restored} and {Draft} of {Path} hold different text; the first is restored, and the second is left where it is or, when both are drafts of one document, goes with the draft of that document.",
					drafts[chosen].DocumentUri,
					drafts[index].DocumentUri,
					target.LocalPath);
			}
		}

		return leftAlone;
	}

	// Deletes the drafts that the restore made obsolete. The flush does not throw when a write fails, so a draft that another one replaces goes only when the store holds the new one with the
	// text that it replaces; read back, because the failure of a write is the thing that must not lose the text. A draft of the same document as its replacement is not here: the store removes
	// it with the write.
	private async Task DeleteObsoleteAsync(DocumentDraftStore store, List<ObsoleteDraft> obsolete, CancellationToken cancellationToken)
	{
		if (obsolete.Count == 0)
			return;

		IReadOnlyList<DocumentDraft> written = obsolete.Exists(static stale => stale.Replacement is not null)
			? (await store.ReadAllAsync(cancellationToken).ConfigureAwait(true)).Drafts
			: [];

		foreach (ObsoleteDraft stale in obsolete)
		{
			if (stale.Replacement is { } replacement && !IsWritten(written, replacement, stale.Content))
			{
				logger.LogWarning("The draft of {Document} is kept: the draft of {Replacement}, which replaces it, was not written.", stale.Draft, replacement);

				continue;
			}

			DocumentDraftResult deleted = await store.DeleteAsync(stale.Draft, cancellationToken).ConfigureAwait(true);

			if (deleted.Failure is { } failure)
				logger.LogWarning("The obsolete draft of {Document} could not be deleted: {Code} {Message}", stale.Draft, failure.Code, failure.Message);
		}
	}

	private bool IsWritten(IReadOnlyList<DocumentDraft> drafts, DocumentUri documentUri, string? content)
	{
		foreach (DocumentDraft draft in drafts)
		{
			if (documents.IdentityPolicy.Comparer.Equals(draft.DocumentUri, documentUri) && string.Equals(draft.Content, content, StringComparison.Ordinal))
				return true;
		}

		return false;
	}

	private void HandleDraftFailed(object? sender, DraftFailedEventArgs e)
		=> logger.LogWarning("A draft of {Document} could not be kept: {Code} {Message}", e.DocumentUri, e.Failure.Code, e.Failure.Message);

	private void HandleTextDropped(object? sender, DocumentDroppedEventArgs e)
		=> _ = DeleteDraftAsync(e.DocumentUri);

	// The user decided that the text is gone: a draft of it must not come back at the next start.
	private async Task DeleteDraftAsync(DocumentUri documentUri)
	{
		if (_store is not { } store)
			return;

		try
		{
			DocumentDraftResult deleted = await store.DeleteAsync(documentUri).ConfigureAwait(true);

			if (deleted.Failure is { } failure)
				logger.LogWarning("The draft of {Document} could not be deleted: {Code} {Message}", documentUri, failure.Code, failure.Message);
		}
		catch (Exception exception) when (exception is not OutOfMemoryException)
		{
			logger.LogWarning(exception, "The draft of {Document} could not be deleted.", documentUri);
		}
	}

	// A draft that the restore made obsolete: it goes once the draft that replaces it (the same text under the spelling of the workspace) is in the store, or at once when nothing replaces it.
	private sealed record ObsoleteDraft(DocumentUri Draft, DocumentUri? Replacement, string? Content);

	// The draft whose text a document was restored with, so a second draft of the same file is compared with it.
	private sealed record RestoredDraft(DocumentUri Source, string Content);
}
