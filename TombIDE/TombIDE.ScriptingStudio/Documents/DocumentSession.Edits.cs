using Microsoft.Extensions.Logging;
using Nickelony.CodeKit.Documents;
using Nickelony.CodeKit.Documents.Replacement;
using Nickelony.CodeKit.Documents.Views.Coordination;
using Nickelony.CodeKit.Documents.Views.Editing;
using Nickelony.CodeKit.LanguageFeatures.Editing;
using Nickelony.Toolkit.AsyncCoordination.Threading;
using Nickelony.Toolkit.LocalPaths;
using Nickelony.Toolkit.Undo;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace TombIDE.ScriptingStudio.Documents;

// Workspace edits: the one applier, over open and closed files, recorded as one undo step.
internal sealed partial class DocumentSession
{
	/// <summary>
	/// Applies the edit of a language service, a code action or a script request to every document it names, open or not, as one undo step.
	/// </summary>
	/// <param name="edit">The edit; it can touch several files and create, rename or delete files.</param>
	/// <param name="description">The text of the undo step, or <see langword="null"/> for the default.</param>
	/// <param name="saveOpenCleanDocuments">Whether a document that a tab shows and that had no unsaved text before the edit is written to its file too (the finishing rule of the silent actions of the shell, as WinForms saved them).</param>
	/// <param name="cancellationToken">A token that cancels the apply.</param>
	/// <param name="keepFailedDocuments">
	/// Whether a document that no tab shows and that could not be written stays open with its text, for a caller that takes the whole edit back; otherwise, it is dropped.
	/// </param>
	/// <returns>What the edit did. A plan with an issue changes nothing; a replacement that fails keeps the documents replaced before it.</returns>
	/// <remarks>
	/// A document that a tab shows keeps its edited text unsaved (the user decides), unless <paramref name="saveOpenCleanDocuments"/> asks for the
	/// save of the ones that were clean: a document with unsaved text of the user is never written by the program, also when the user typed it
	/// while the edit was applied (the document then stays unsaved, which is no failure). A document that no tab shows is
	/// written to its file by the apply (an <see cref="DocumentSaveOrigin.Program"/> save), and closed again, so the store keeps no clean
	/// document that nobody sees.
	/// </remarks>
	public async Task<DocumentEditResult> ApplyEditAsync(WorkspaceEdit edit, string? description = null, bool saveOpenCleanDocuments = false, CancellationToken cancellationToken = default, bool keepFailedDocuments = false)
	{
		ObjectDisposedException.ThrowIf(_isDisposed, this);

		// A file operation acts on the entry that it names, never on what a link leads to: an edit that deletes, renames or replaces a junction or a symbolic link is refused whole, before the
		// mapping below, so the message names the path as the caller gave it.
		if (FindLinkedEntry(edit) is { } linkedPath)
		{
			_logger.LogWarning("A workspace edit names the link {Path}, so it was not applied.", linkedPath);

			return new DocumentEditResult(Succeeded: false, ChangedDocuments: 0, Failure: $"The edit names {linkedPath}, which is a junction or a symbolic link, so it changed nothing.");
		}

		// The text edits of the edit are named by the spelling of the workspace, so an edit that names the real path of a file with an open tab goes into the buffer of the tab, and never
		// into the file behind the unsaved text of the user. A file operation keeps the name of its entry and maps the folder only (see InEntrySpelling).
		edit = InWorkspaceSpelling(edit);

		// A file that a policy keeps read-only (the library of a language server) is never changed, whoever asks: the edit changes nothing.
		if (FindReadOnlyPath(edit) is { } readOnlyPath)
		{
			_logger.LogWarning("A workspace edit names the read-only file {Path}, so it was not applied.", readOnlyPath);

			return new DocumentEditResult(Succeeded: false, ChangedDocuments: 0, Failure: $"The edit names {Path.GetFileName(readOnlyPath)}, which is read-only, so it changed nothing.");
		}

		// Which documents a tab shows without unsaved text, before the edit changes them. An editor that did not publish its typing yet counts as unsaved text.
		HashSet<DocumentUri> openClean = new(IdentityPolicy.Comparer);

		if (saveOpenCleanDocuments)
		{
			foreach (DocumentSnapshot snapshot in Store.GetSnapshots())
			{
				if (!IsModified(snapshot.DocumentUri) && _coordinator.GetAttachedViews(snapshot.DocumentUri).Count > 0)
					_ = openClean.Add(snapshot.DocumentUri);
			}
		}

		// The apply joins the group of the caller, so a named step wraps the group of the applier.
		using UndoGroup? group = description is null ? null : Undo.UndoTracker.BeginGroup(description);

		// The applier opens the closed files with the shared options, whose encoding selector gives an ASCII game script Windows-1252.
		WorkspaceEditApplyResult applied = await _applier.ApplyAsync(edit, cancellationToken).ConfigureAwait(true);

		// The views that show a changed document catch up on the dispatcher, and the one that holds the recording of a document puts its undo entry into the step then:
		// the call ends, and the saves below start, only after that, so a Ctrl+Z at once takes the whole edit back and a save never meets a view that is behind.
		await SettleViewsAsync().ConfigureAwait(true);

		// Whatever the apply wrote or opened is settled first, so a failure below does not leave a clean document tracked or a save unannounced. A document that the store keeps held
		// (every close answered "in progress") is reported with the result, and not forgotten.
		List<string> held = [];

		foreach (DocumentSnapshot saved in applied.SavedDocuments)
		{
			RaiseSaved(saved.DocumentUri, DocumentSaveOrigin.Program);

			if (applied.OpenedDocuments.Contains(saved.DocumentUri, IdentityPolicy.Comparer) && !await CloseAsync(saved.DocumentUri, CancellationToken.None).ConfigureAwait(true))
				held.Add(NameOf(saved.DocumentUri));
		}

		// The open documents that were clean are written as automation saves, after a completed replacement only (a file never holds half of an edit).
		List<string> unsaved = [];

		if (openClean.Count > 0 && applied.Replacement is { Outcome: DocumentReplacementOutcome.Applied } replacement)
		{
			// A document that the edit replaced more than once has the text of the last time.
			Dictionary<DocumentUri, string> editedTexts = new(IdentityPolicy.Comparer);

			foreach (DocumentReplacementChange change in replacement.Changes)
				editedTexts[change.DocumentUri] = change.AfterContent;

			foreach (DocumentUri cleanDocument in replacement.ChangedDocumentUris.Where(openClean.Contains))
			{
				string editedText = editedTexts[cleanDocument];
				DocumentSessionSaveResult saved = await SaveAsync(cleanDocument, DocumentSaveOrigin.Program, CancellationToken.None, editedText).ConfigureAwait(true);

				// An editor that was still publishing the change answers "held back": once more after it settled.
				if (saved.Outcome == DocumentSessionSaveOutcome.HeldBack)
				{
					await SettleViewsAsync().ConfigureAwait(true);
					saved = await SaveAsync(cleanDocument, DocumentSaveOrigin.Program, CancellationToken.None, editedText).ConfigureAwait(true);
				}

				// The user typed in it since the edit, and decides when that is saved.
				if (saved.Outcome == DocumentSessionSaveOutcome.Outdated)
					continue;

				if (!saved.Succeeded)
				{
					_logger.LogWarning("A workspace edit changed the open document {Document}, which could not be saved: {Reason}", cleanDocument, saved.Reason ?? saved.Outcome.ToString());
					unsaved.Add($"{NameOf(cleanDocument)} ({saved.Reason ?? saved.Outcome.ToString()})");
				}
			}
		}

		// A file that this edit created and whose first save failed on a stamp that changed (a watcher or an indexer touched the empty file between its creation and the commit), or
		// because a file operation held the document at that moment (the reload that the watcher starts for the file just written; seen in a full run of the suite as OperationInProgress),
		// is saved again: the file is ours, and it is still empty, so no text of anybody is overwritten. The reason of every failed save is logged.
		HashSet<DocumentUri> created = new(edit.Changes.OfType<CreateFile>().Select(static change => change.DocumentUri), IdentityPolicy.Comparer);
		Dictionary<DocumentUri, DocumentSaveResult> failedSaves = new(applied.FailedSaves, IdentityPolicy.Comparer);

		foreach ((DocumentUri uri, DocumentSaveResult save) in applied.FailedSaves)
		{
			_logger.LogWarning("The save of {Document} failed: {Reason}", uri, DescribeSave(save));

			if (!created.Contains(uri) || !IsEmptyFile(uri.LocalPath) || !await SaveCreatedFileAgainAsync(uri, save).ConfigureAwait(true))
				continue;

			_ = failedSaves.Remove(uri);
			RaiseSaved(uri, DocumentSaveOrigin.Program);

			if (applied.OpenedDocuments.Contains(uri, IdentityPolicy.Comparer) && !await CloseAsync(uri, CancellationToken.None).ConfigureAwait(true))
				held.Add(NameOf(uri));
		}

		// A closed file that the apply opened and could not write (a character that its encoding cannot store: Windows-1252 for an ASCII game script) must not stay behind as a
		// tracked document with unsaved text and no tab: it is closed again, so the file and the store are as they were. A file that this edit
		// created is deleted again when it is still empty, so the next attempt creates it with its content instead of finding an empty file and leaving it as it is.
		foreach (DocumentUri failed in keepFailedDocuments ? [] : failedSaves.Keys.Where(uri => applied.OpenedDocuments.Contains(uri, IdentityPolicy.Comparer) || _coordinator.GetAttachedViews(uri).Count == 0).ToList())
		{
			_ = await DiscardAsync(failed, CancellationToken.None).ConfigureAwait(true);

			if (!await CloseAsync(failed, CancellationToken.None).ConfigureAwait(true))
				held.Add(NameOf(failed));

			if (created.Contains(failed))
				DeleteIfEmpty(failed.LocalPath);
		}

		if (applied.Confirmation is WorkspaceEditConfirmationOutcome.Declined or WorkspaceEditConfirmationOutcome.NoHook or WorkspaceEditConfirmationOutcome.Canceled)
			return new DocumentEditResult(Succeeded: false, ChangedDocuments: 0, Failure: "The edit was not confirmed, so it changed nothing.");

		if (applied.ResourceOperations.FirstOrDefault(static step => step.Outcome == ResourceOperationOutcome.Failed) is { } failedStep)
		{
			_logger.LogWarning("A file operation of a workspace edit failed and ended it: {Message}", failedStep.Failure?.Message);

			return new DocumentEditResult(Succeeded: false, ChangedDocuments: applied.Replacement?.ChangedDocumentUris.Count ?? 0, Failure: failedStep.Failure?.Message ?? "A file operation of the edit failed.");
		}

		if (!applied.Plan.Succeeded)
		{
			WorkspaceEditPlanIssue issue = applied.Plan.Issues[0];

			_logger.LogWarning("A workspace edit cannot be applied: {Kind} in {Document}.", issue.Kind, issue.DocumentUri);

			return new DocumentEditResult(Succeeded: false, ChangedDocuments: 0, Failure: $"The edit cannot be applied: {issue.Kind} in {NameOf(issue.DocumentUri)}.")
			{
				IsOutdated = issue.Kind == WorkspaceEditPlanIssueKind.DocumentChanged
			};
		}

		DocumentReplacementResult? replaced = applied.Replacement;
		int changed = replaced?.ChangedDocumentUris.Count ?? 0;

		if (replaced is not null && replaced.Outcome != DocumentReplacementOutcome.Applied)
		{
			_logger.LogWarning("A workspace edit was applied to {Count} documents only: {Message}", changed, replaced.Failure?.Message);

			return new DocumentEditResult(Succeeded: false, ChangedDocuments: changed, Failure: $"The edit was applied to {changed} document(s) only: {replaced.Failure?.Message}");
		}

		if (failedSaves.Count > 0 || unsaved.Count > 0)
		{
			string names = string.Join(", ", failedSaves.Select(pair => $"{NameOf(pair.Key)} ({DescribeSave(pair.Value)})").Concat(unsaved));

			_logger.LogWarning("A workspace edit changed documents that could not be written: {Documents}.", names);

			return new DocumentEditResult(Succeeded: false, ChangedDocuments: changed, Failure: $"The edit changed {names}, which could not be saved.");
		}

		if (held.Count > 0)
		{
			string names = string.Join(", ", held);

			// The files are written; what is wrong is the store, which still holds a document that no tab shows.
			return new DocumentEditResult(Succeeded: false, ChangedDocuments: changed, Failure: $"The edit was written, but the store still holds {names} after {StoreRetries.MaxAttempts} tries to close it.");
		}

		return new DocumentEditResult(Succeeded: true, ChangedDocuments: changed);
	}

	/// <summary>
	/// Completes when everything that was posted to the UI thread before the call has run, so the refresh of the open views after a change of the store is done.
	/// </summary>
	/// <returns>A task that completes on the UI thread after the pending work.</returns>
	/// <remarks>
	/// The refresh is posted at normal priority and can post again, so two rounds at background priority, which run after every normal one, cover it.
	/// </remarks>
	public async Task SettleViewsAsync()
	{
		for (int round = 0; round < 2; round++)
		{
			var done = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

			_dispatcher.Post(() => done.SetResult(), UiDispatcherPriority.Background);

			await done.Task.ConfigureAwait(true);
		}
	}

	/// <summary>
	/// Keeps the files that a predicate names read-only: the editors of a policy's files do not take typing (the policy marks them) and no workspace edit
	/// changes, creates, renames or deletes them.
	/// </summary>
	/// <param name="isReadOnly">Tells whether the file with a full path is read-only.</param>
	/// <returns>A registration that removes the policy.</returns>
	public IDisposable AddReadOnlyPolicy(Func<string, bool> isReadOnly)
	{
		_readOnlyPolicies.Add(isReadOnly);

		return new ReadOnlyPolicyHandle(this, isReadOnly);
	}

	/// <summary>
	/// Determines whether a policy keeps a file read-only.
	/// </summary>
	/// <param name="path">The full path of the file.</param>
	/// <returns><see langword="true"/> when a policy names the file.</returns>
	public bool IsReadOnlyPath(string path)
		=> _readOnlyPolicies.Any(policy => policy(path));

	// Saves a file that the edit created once more, up to a second, while a stamp conflict or a file operation of the store stands in the way. The file must still be the empty file
	// that this edit created before every try: a file that another process wrote into meanwhile is never taken for ours, whatever stamp the store observed.
	internal async Task<bool> SaveCreatedFileAgainAsync(DocumentUri uri, DocumentSaveResult first)
	{
		DocumentSaveResult last = first;

		if (last.Outcome == DocumentSaveOutcome.OperationInProgress)
			await Task.Delay(StoreRetries.Delay).ConfigureAwait(true);

		RetryResult result = await StoreRetries.RunAsync(
			() => IsEmptyFile(uri.LocalPath),
			async _ =>
			{
				if (last.Outcome is not (DocumentSaveOutcome.ExternalFileConflict or DocumentSaveOutcome.OperationInProgress) || !Store.TryGetSnapshot(uri, out DocumentSnapshot? current))
					return RetryAnswer.Failed;

				// The stamp that the store observed in a conflict is the empty file as it is now; after a wait the tracked stamp is the one to expect.
				var expected = last.Outcome == DocumentSaveOutcome.ExternalFileConflict && last.ObservedOnDiskStamp is { } observed ? observed : current.OnDiskStamp;
				DocumentViewCoordinatorDocumentResult<DocumentSaveResult> again = await _coordinator.SaveAsync(new DocumentSaveRequest(current.Identity, expected), CancellationToken.None).ConfigureAwait(true);

				if (again.StoreResult is not { } saved)
					return RetryAnswer.Failed;

				last = saved;

				return saved.Outcome switch
				{
					DocumentSaveOutcome.Saved => RetryAnswer.Done,
					DocumentSaveOutcome.OperationInProgress => RetryAnswer.Busy,
					DocumentSaveOutcome.ExternalFileConflict => RetryAnswer.Conflict,
					_ => RetryAnswer.Failed
				};
			},
			Task.Delay,
			CancellationToken.None).ConfigureAwait(true);

		switch (result)
		{
			case RetryResult.Done:
				return true;

			case RetryResult.GaveUp:
				_logger.LogWarning("The created file {Document} could not be saved after {Count} tries: {Reason}", uri, StoreRetries.MaxAttempts, DescribeSave(last));

				break;

			default:
				_logger.LogWarning("The created file {Document} is not saved again: it is no longer the empty file that the edit created, or the store cannot save it ({Reason}).", uri, DescribeSave(last));

				break;
		}

		return false;
	}

	// The outcome and the message of a failed save, so a failure names its reason and not only its file.
	private static string DescribeSave(DocumentSaveResult save)
		=> save.Failure is { } failure ? $"{save.Outcome}: {failure.Message}" : save.ObservedOnDiskStamp is { } stamp ? $"{save.Outcome}, the file on disk changed ({stamp})" : save.Outcome.ToString();

	private static bool IsEmptyFile(string? path)
		=> path is not null && File.Exists(path) && new FileInfo(path).Length == 0;

	private void DeleteIfEmpty(string? path)
	{
		try
		{
			if (path is not null && IsEmptyFile(path))
				File.Delete(path);
		}
		catch (IOException exception)
		{
			_logger.LogWarning(exception, "The empty file {Path} that a failed edit created could not be deleted.", path);
		}
	}

	private WorkspaceEdit InWorkspaceSpelling(WorkspaceEdit edit)
	{
		// A document of a text edit is found by its final path: that is the buffer of the tab.
		DocumentUri Map(DocumentUri uri)
		{
			if (uri.LocalPath is not { } path)
				return uri;

			string mapped = InWorkspaceSpelling(path);

			return string.Equals(mapped, path, StringComparison.Ordinal) ? uri : DocumentUri.FromLocalPath(mapped);
		}

		// An entry of a file operation is named by the folder that holds it and by its own name, which is never resolved: a junction or a symbolic link is the entry, and what it leads to is
		// not touched.
		DocumentUri MapEntry(DocumentUri uri)
		{
			if (uri.LocalPath is not { } path)
				return uri;

			string mapped = InEntrySpelling(path);

			return string.Equals(mapped, path, StringComparison.Ordinal) ? uri : DocumentUri.FromLocalPath(mapped);
		}

		bool changed = false;
		List<WorkspaceChange> changes = [];

		foreach (WorkspaceChange change in edit.Changes)
		{
			WorkspaceChange mapped = change switch
			{
				TextDocumentEdit text => text with { DocumentUri = Map(text.DocumentUri) },
				CreateFile create => create with { DocumentUri = MapEntry(create.DocumentUri) },
				DeleteFile delete => delete with { DocumentUri = MapEntry(delete.DocumentUri) },
				RenameFile rename => rename with { OldDocumentUri = MapEntry(rename.OldDocumentUri), NewDocumentUri = MapEntry(rename.NewDocumentUri) },
				_ => change
			};

			changed |= !mapped.Equals(change);
			changes.Add(mapped);
		}

		return changed ? new WorkspaceEdit(changes) : edit;
	}

	// The spelling of an entry that a file operation names: the workspace spelling of its folder with the name as given (the folder is where the entry lives; the entry is not followed).
	private string InEntrySpelling(string path)
	{
		string name = Path.GetFileName(path);

		if (Path.GetDirectoryName(path) is not { Length: > 0 } folder || name.Length == 0)
			return path;

		return Path.Combine(InWorkspaceSpelling(folder), name);
	}

	// The first path of a file operation (as given) whose entry exists and is itself a junction or a symbolic link, or null when there is none. Created, deleted, renamed and overwritten
	// entries count, which are the ones that an operation changes.
	private string? FindLinkedEntry(WorkspaceEdit edit)
	{
		foreach (WorkspaceChange change in edit.Changes)
		{
			IEnumerable<DocumentUri> uris = change switch
			{
				CreateFile create => [create.DocumentUri],
				DeleteFile delete => [delete.DocumentUri],
				RenameFile rename => [rename.OldDocumentUri, rename.NewDocumentUri],
				_ => []
			};

			foreach (DocumentUri uri in uris)
			{
				if (uri.LocalPath is { Length: > 0 } path && IsLinkEntry(InEntrySpelling(path)))
					return path;
			}
		}

		return null;
	}

	// Tells whether the entry at a path exists and is a link. An entry whose attributes cannot be read is taken for a link (the probe of the library fails closed the same way), and a path
	// that names nothing, or that is no path, is not one.
	private static bool IsLinkEntry(string path)
	{
		try
		{
			return FileSystemLinkProbe.IsLink(path, File.GetAttributes(path));
		}
		catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException or PathTooLongException or ArgumentException or NotSupportedException)
		{
			return false;
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			return true;
		}
	}

	private string? FindReadOnlyPath(WorkspaceEdit edit)
	{
		if (_readOnlyPolicies.Count == 0)
			return null;

		foreach (WorkspaceChange change in edit.Changes)
		{
			IEnumerable<DocumentUri> uris = change switch
			{
				TextDocumentEdit textEdit => [textEdit.DocumentUri],
				CreateFile create => [create.DocumentUri],
				DeleteFile delete => [delete.DocumentUri],
				RenameFile rename => [rename.OldDocumentUri, rename.NewDocumentUri],
				_ => []
			};

			foreach (DocumentUri uri in uris)
			{
				if (uri.LocalPath is { Length: > 0 } path && IsReadOnlyPath(path))
					return path;
			}
		}

		return null;
	}

	private sealed class ReadOnlyPolicyHandle(DocumentSession owner, Func<string, bool> policy) : IDisposable
	{
		public void Dispose()
			=> _ = owner._readOnlyPolicies.Remove(policy);
	}
}
