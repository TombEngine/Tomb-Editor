using Microsoft.Extensions.Logging;
using Nickelony.CodeKit.Documents;
using Nickelony.CodeKit.Documents.FileSystem;
using Nickelony.CodeKit.Documents.Views;
using Nickelony.CodeKit.Documents.Views.Coordination;
using Nickelony.Toolkit.EditorGroups;
using Nickelony.Toolkit.LocalPaths;
using Nickelony.Toolkit.TextFiles;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombLib.Scripting.Wpf.Editor;

namespace TombIDE.ScriptingStudio.Documents;

// Saving, discarding and the questions about unsaved text: which documents have any, what to call them, and how a save ends.
internal sealed partial class DocumentSession
{
	/// <summary>
	/// Gets the name of a document as the user knows it: the file name.
	/// </summary>
	/// <param name="documentUri">The document.</param>
	/// <returns>The file name, or the text of the URI for a document with no file.</returns>
	public string NameOf(DocumentUri documentUri)
		=> documentUri.LocalPath is { } path ? Path.GetFileName(path) : documentUri.ToString();

	/// <summary>
	/// Lists the documents with unsaved text, each once: the documents of the tabs in layout order, then the ones no tab shows (an edit that opened
	/// a document and left it unsaved).
	/// </summary>
	/// <returns>The documents.</returns>
	public IReadOnlyList<DocumentUri> GetModifiedDocuments()
	{
		var documents = new List<DocumentUri>();

		foreach (EditorTab tab in Layout.Groups.SelectMany(static group => group.Tabs))
		{
			if (tab.Tag is IStudioEditor && IsModified(tab.DocumentUri) && !documents.Contains(tab.DocumentUri, IdentityPolicy.Comparer))
				documents.Add(tab.DocumentUri);
		}

		foreach (DocumentSnapshot snapshot in Store.GetSnapshots())
		{
			if (snapshot.IsDirty && !documents.Contains(snapshot.DocumentUri, IdentityPolicy.Comparer))
				documents.Add(snapshot.DocumentUri);
		}

		return documents;
	}

	/// <summary>
	/// Shows the tab of a document, so the user sees what a question is about.
	/// </summary>
	/// <param name="documentUri">The document.</param>
	public void ShowDocument(DocumentUri documentUri)
	{
		if (Layout.FindTab(documentUri) is { } tab)
			Layout.Activate(tab);
	}

	/// <summary>
	/// Saves a document: publishes what its editors typed and writes the file.
	/// </summary>
	/// <param name="documentUri">The document.</param>
	/// <param name="origin">Who asks for the save; <see cref="Saved"/> carries it, so build on save can ignore a save the user did not make.</param>
	/// <param name="cancellationToken">A token that cancels the save.</param>
	/// <param name="onlyText">The one text that may be written, or <see langword="null"/> for the text that the document has when the save gets to it, with what the user typed until then.</param>
	/// <returns>What the save did; a failure carries its reason and changes nothing on disk.</returns>
	public Task<DocumentSessionSaveResult> SaveAsync(DocumentUri documentUri, DocumentSaveOrigin origin = DocumentSaveOrigin.User, CancellationToken cancellationToken = default, string? onlyText = null)
		=> UnderRenameGateAsync(() => SaveCoreAsync(documentUri, origin, onlyText, cancellationToken), cancellationToken);

	// Every write of the file of an open document (a save, a save with another format, the answer "keep mine" to a conflict, Save As and the rename of the studio) runs here, one at a time with the
	// follow of a rename, so a tab never moves to a renamed file while a write of its old path is running, and no write starts on a document that was just closed.
	// The autosaver writes only documents with unsaved text, which the follow does not move, and its stamp no longer matches after a rename, so it cannot write the old path under a tab that
	// moves. A rename that a workspace edit makes is not under the gate; one that puts a file at the old path is caught by the look at the old path in the step.
	private async Task<TResult> UnderRenameGateAsync<TResult>(Func<Task<TResult>> write, CancellationToken cancellationToken)
	{
		// A canceled token throws the plain cancellation, as before the gate (the wait of the gate would throw its subclass).
		cancellationToken.ThrowIfCancellationRequested();

		if (_renameGate.CurrentCount == 0)
			RenameGateBusy?.Invoke(this, EventArgs.Empty);

		await _renameGate.WaitAsync(cancellationToken).ConfigureAwait(true);

		try
		{
			return await write().ConfigureAwait(true);
		}
		finally
		{
			_ = _renameGate.Release();
		}
	}

	private async Task<DocumentSessionSaveResult> SaveCoreAsync(DocumentUri documentUri, DocumentSaveOrigin origin, string? onlyText, CancellationToken cancellationToken)
	{
		RaiseSaving(documentUri, origin);

		if (origin == DocumentSaveOrigin.User)
			CommitInput(documentUri);

		await SettleViewConflictsAsync(documentUri, origin, cancellationToken).ConfigureAwait(true);

		DocumentViewCoordinatorPublicationResult published = await PublishPendingEditsAsync(documentUri, cancellationToken).ConfigureAwait(true);

		if (published.Snapshot is not { } current)
			return NotPublished(published, cancellationToken);

		if (onlyText is not null && current.Content != onlyText)
			return new DocumentSessionSaveResult(DocumentSessionSaveOutcome.Outdated, "The text of the document is another one by now.");

		// A character the encoding of the file cannot store is found before anything is written: the file is never changed on the way (the store refuses
		// the write), and the caller can ask the user what to do instead of reporting a failed write.
		if (current.IsDirty && DocumentFormats.FindUnencodable(current.Content, current.FileFormat.Encoding) is { } unencodable)
		{
			return new DocumentSessionSaveResult(
				DocumentSessionSaveOutcome.Unencodable,
				$"The character {unencodable.Text} (line {unencodable.Line}, column {unencodable.Column}) cannot be stored in {current.FileFormat.EncodingDisplayName}.",
				unencodable,
				current.FileFormat.EncodingDisplayName);
		}

		DocumentViewCoordinatorDocumentResult<DocumentSaveResult> saved = await _coordinator
			.SaveAsync(new DocumentSaveRequest(current.Identity, ExpectedStamp(current, origin)), cancellationToken)
			.ConfigureAwait(true);

		if (saved.StoreResult is not { } result)
			return new DocumentSessionSaveResult(DocumentSessionSaveOutcome.HeldBack, "An editor holds text that it could not publish.");

		switch (result.Outcome)
		{
			case DocumentSaveOutcome.Saved:
				// A document with nothing unsaved writes nothing and announces nothing.
				if (current.IsDirty)
					RaiseSaved(current.DocumentUri, origin);

				return new DocumentSessionSaveResult(DocumentSessionSaveOutcome.Saved);

			case DocumentSaveOutcome.ExternalFileConflict:
				return new DocumentSessionSaveResult(DocumentSessionSaveOutcome.Conflict, Describe(result), ObservedStamp: result.ObservedOnDiskStamp);

			default:
				_logger.LogWarning("The document {Document} was not saved: {Outcome}.", documentUri, result.Outcome);

				return new DocumentSessionSaveResult(DocumentSessionSaveOutcome.Failed, Describe(result));
		}
	}

	/// <summary>
	/// Saves a document as another file: the file is written at the new path, and the document, with every editor and tab of it, takes that file.
	/// </summary>
	/// <param name="documentUri">The document.</param>
	/// <param name="destinationPath">The full path of the new file, which must not exist.</param>
	/// <param name="origin">Who asks for the save.</param>
	/// <param name="cancellationToken">A token that cancels the save.</param>
	/// <returns>What the save did; a destination that exists, or a text the format cannot store, fails with the reason and writes nothing.</returns>
	public Task<DocumentSessionSaveResult> SaveAsAsync(
		DocumentUri documentUri,
		string destinationPath,
		DocumentSaveOrigin origin = DocumentSaveOrigin.User,
		CancellationToken cancellationToken = default)
		=> UnderRenameGateAsync(() => SaveAsCoreAsync(documentUri, destinationPath, origin, cancellationToken), cancellationToken);

	private async Task<DocumentSessionSaveResult> SaveAsCoreAsync(DocumentUri documentUri, string destinationPath, DocumentSaveOrigin origin, CancellationToken cancellationToken)
	{
		// The tab takes the file under the spelling of the workspace, so the next open of the file by either spelling finds it.
		destinationPath = InWorkspaceSpelling(destinationPath);

		// The .editorconfig that applies is the one of the new place of the file.
		RaiseSaving(documentUri, origin, destinationPath);

		if (origin == DocumentSaveOrigin.User)
			CommitInput(documentUri);

		await SettleViewConflictsAsync(documentUri, origin, cancellationToken).ConfigureAwait(true);

		DocumentViewCoordinatorPublicationResult published = await PublishPendingEditsAsync(documentUri, cancellationToken).ConfigureAwait(true);

		if (published.Snapshot is not { } current)
			return NotPublished(published, cancellationToken);

		if (DocumentFormats.FindUnencodable(current.Content, current.FileFormat.Encoding) is { } unencodable)
		{
			return new DocumentSessionSaveResult(
				DocumentSessionSaveOutcome.Unencodable,
				$"The character {unencodable.Text} (line {unencodable.Line}, column {unencodable.Column}) cannot be stored in {current.FileFormat.EncodingDisplayName}.",
				unencodable,
				current.FileFormat.EncodingDisplayName);
		}

		var saved = (await _coordinator.SaveAsAsync(new DocumentSaveAsRequest(current.Identity, current.OnDiskStamp, destinationPath), cancellationToken).ConfigureAwait(true)).StoreResult;

		// A file that another program changed before the watcher reloaded it is a conflict for the stamp of the request, although the save only reads the text of
		// the document and leaves that file alone: the stamp the store observed is the file as it is now, so one retry writes the text.
		if (saved is { Outcome: DocumentSaveAsOutcome.ExternalFileConflict, ObservedOnDiskStamp: { } observed })
			saved = (await _coordinator.SaveAsAsync(new DocumentSaveAsRequest(current.Identity, observed, destinationPath), cancellationToken).ConfigureAwait(true)).StoreResult;

		if (saved.Outcome == DocumentSaveAsOutcome.SavedAs)
		{
			RaiseSaved(DocumentUri.FromLocalPath(Path.GetFullPath(destinationPath)), origin);

			return new DocumentSessionSaveResult(DocumentSessionSaveOutcome.Saved);
		}

		_logger.LogWarning("The document {Document} was not saved as {Destination}: {Outcome}.", documentUri, destinationPath, saved.Outcome);

		return new DocumentSessionSaveResult(DocumentSessionSaveOutcome.Failed, saved.Failure is { } failure ? $"{saved.Outcome} ({failure.Code}): {failure.Message}" : saved.Outcome.ToString());
	}

	/// <summary>
	/// Saves a document in another encoding (and with or without a byte-order mark): the document takes the format, then the file is written.
	/// </summary>
	/// <param name="documentUri">The document.</param>
	/// <param name="format">The encoding and the byte-order mark to write with; the line terminator style of the document is kept.</param>
	/// <param name="origin">Who asks for the save.</param>
	/// <param name="cancellationToken">A token that cancels the save.</param>
	/// <returns>What the save did. A write that fails (the text holds a character the encoding cannot store, or the file changed on disk) leaves the document in the format it had and the file as it was.</returns>
	public Task<DocumentSessionSaveResult> SaveWithFormatAsync(
		DocumentUri documentUri,
		TextFileFormat format,
		DocumentSaveOrigin origin = DocumentSaveOrigin.User,
		CancellationToken cancellationToken = default)
		=> UnderRenameGateAsync(() => SaveWithFormatCoreAsync(documentUri, format, origin, cancellationToken), cancellationToken);

	private async Task<DocumentSessionSaveResult> SaveWithFormatCoreAsync(
		DocumentUri documentUri,
		TextFileFormat format,
		DocumentSaveOrigin origin,
		CancellationToken cancellationToken)
	{
		RaiseSaving(documentUri, origin);

		if (origin == DocumentSaveOrigin.User)
			CommitInput(documentUri);

		await SettleViewConflictsAsync(documentUri, origin, cancellationToken).ConfigureAwait(true);

		DocumentViewCoordinatorPublicationResult published = await PublishPendingEditsAsync(documentUri, cancellationToken).ConfigureAwait(true);

		if (published.Snapshot is not { } current)
			return NotPublished(published, cancellationToken);

		if (DocumentFormats.FindUnencodable(current.Content, format.Encoding) is { } unencodable)
		{
			return new DocumentSessionSaveResult(
				DocumentSessionSaveOutcome.Unencodable,
				$"The character {unencodable.Text} (line {unencodable.Line}, column {unencodable.Column}) cannot be stored in {format.EncodingDisplayName}.",
				unencodable,
				format.EncodingDisplayName);
		}

		TextFileFormat previous = current.FileFormat;
		TextFileFormat target = previous with { Encoding = format.Encoding, HasBom = format.HasBom };

		// The format reaches the document through a replacement with the same text, so every editor of the document follows.
		if (target != previous)
		{
			var replaced = await _coordinator
				.ReplaceAsync(new DocumentReplaceRequest(current.Identity, current.Content, target), cancellationToken)
				.ConfigureAwait(true);

			if (replaced.StoreResult is not { Applied: true, Snapshot: { } changed })
				return new DocumentSessionSaveResult(DocumentSessionSaveOutcome.HeldBack, "The document could not take the new format.");

			current = changed;
		}

		var saved = await _coordinator
			.SaveAsync(new DocumentSaveRequest(current.Identity, ExpectedStamp(current, origin)), cancellationToken)
			.ConfigureAwait(true);

		if (saved.StoreResult is { Outcome: DocumentSaveOutcome.Saved })
		{
			RaiseSaved(current.DocumentUri, origin);

			return new DocumentSessionSaveResult(DocumentSessionSaveOutcome.Saved);
		}

		// The file was not written: the document goes back to the format it had.
		if (target != previous && (saved.StoreResult?.Snapshot ?? saved.BlockedSnapshot) is { } kept)
			_ = await _coordinator.ReplaceAsync(new DocumentReplaceRequest(kept.Identity, kept.Content, previous), CancellationToken.None).ConfigureAwait(true);

		DocumentSaveResult? result = saved.StoreResult;

		return result is null
			? new DocumentSessionSaveResult(DocumentSessionSaveOutcome.HeldBack, "An editor holds text that it could not publish.")
			: new DocumentSessionSaveResult(result.Outcome == DocumentSaveOutcome.ExternalFileConflict ? DocumentSessionSaveOutcome.Conflict : DocumentSessionSaveOutcome.Failed, Describe(result), ObservedStamp: result.ObservedOnDiskStamp);
	}

	/// <summary>
	/// Settles a save that met a file another program changed: the text of the document overwrites the file, or the file replaces the text.
	/// </summary>
	/// <param name="documentUri">The document.</param>
	/// <param name="observed">The stamp the conflicting save reported (<see cref="DocumentSessionSaveResult.ObservedStamp"/>); a file that changed again since is a new conflict.</param>
	/// <param name="mode"><see cref="DocumentConflictResolutionMode.ResolveWithLogical"/> overwrites the file with the text of the document (as WinForms wrote the file),
	/// <see cref="DocumentConflictResolutionMode.ResolveWithDisk"/> reloads the file and drops the unsaved text.</param>
	/// <param name="origin">Who asks; an overwrite is announced as a save of this origin.</param>
	/// <param name="cancellationToken">A token that cancels the resolution.</param>
	/// <returns>
	/// <see cref="DocumentSessionSaveOutcome.Saved"/> when the document and the file agree again (the file was written, or the text was dropped for the file);
	/// <see cref="DocumentSessionSaveOutcome.Conflict"/> when the file changed once more; a failure otherwise, with the document as it was.
	/// </returns>
	public Task<DocumentSessionSaveResult> ResolveConflictAsync(
		DocumentUri documentUri,
		FileStamp observed,
		DocumentConflictResolutionMode mode,
		DocumentSaveOrigin origin = DocumentSaveOrigin.User,
		CancellationToken cancellationToken = default)
		=> UnderRenameGateAsync(() => ResolveConflictCoreAsync(documentUri, observed, mode, origin, cancellationToken), cancellationToken);

	private async Task<DocumentSessionSaveResult> ResolveConflictCoreAsync(
		DocumentUri documentUri,
		FileStamp observed,
		DocumentConflictResolutionMode mode,
		DocumentSaveOrigin origin,
		CancellationToken cancellationToken)
	{
		// "Keep mine" writes the text of the user, with the cell that is being edited; "Reload" drops it.
		if (origin == DocumentSaveOrigin.User && mode == DocumentConflictResolutionMode.ResolveWithLogical)
			CommitInput(documentUri);

		DocumentViewCoordinatorPublicationResult published = await PublishPendingEditsAsync(documentUri, cancellationToken).ConfigureAwait(true);

		if (published.Snapshot is not { } current)
			return NotPublished(published, cancellationToken);

		DocumentConflictResolutionResult? resolved = (await _coordinator
			.ResolveExternalConflictAsync(new DocumentConflictResolutionRequest(current.Identity, observed, mode), cancellationToken)
			.ConfigureAwait(true)).StoreResult;

		switch (resolved?.Outcome)
		{
			case DocumentConflictResolutionOutcome.ResolvedWithLogical:
				RaiseSaved(documentUri, origin);

				return new DocumentSessionSaveResult(DocumentSessionSaveOutcome.Saved);

			// The unsaved text was dropped for the file: its draft must not come back.
			case DocumentConflictResolutionOutcome.ResolvedWithDisk:
				TextDropped?.Invoke(this, new DocumentDroppedEventArgs(documentUri));

				return new DocumentSessionSaveResult(DocumentSessionSaveOutcome.Saved);

			case DocumentConflictResolutionOutcome.ExternalFileConflict:
				return new DocumentSessionSaveResult(DocumentSessionSaveOutcome.Conflict, resolved.Outcome.ToString(), ObservedStamp: resolved.ObservedOnDiskStamp);

			case null:
				return new DocumentSessionSaveResult(DocumentSessionSaveOutcome.HeldBack, "An editor holds text that it could not publish.");

			default:
				_logger.LogWarning("The conflict of the document {Document} was not resolved: {Outcome}.", documentUri, resolved.Outcome);

				return new DocumentSessionSaveResult(
					DocumentSessionSaveOutcome.Failed,
					resolved.Failure is { } failure ? $"{resolved.Outcome} ({failure.Code}): {failure.Message}" : resolved.Outcome.ToString());
		}
	}

	/// <summary>
	/// Drops the unsaved text of a document: the editors show the file again.
	/// </summary>
	/// <param name="documentUri">The document.</param>
	/// <param name="cancellationToken">A token that cancels the discard.</param>
	/// <param name="onlyText">The one text that may be dropped, or <see langword="null"/> for any, with what the user typed until then.</param>
	/// <returns><see langword="true"/> when the document holds the text of its file.</returns>
	public async Task<bool> DiscardAsync(DocumentUri documentUri, CancellationToken cancellationToken = default, string? onlyText = null)
	{
		// The answer "Don't save" drops what a box holds as well (a cell that is being edited), before any stop step or draft could write it.
		if (onlyText is null)
			CancelInput(documentUri);

		var applied = false;

		// A file operation can hold the document at that moment (the reload that the watcher starts for a file that was just written): the discard is asked again for
		// a moment, as the close is.
		_ = await StoreRetries.RunAsync(
			static () => true,
			async token =>
			{
				// The user can type while the discard waits to be asked again, and an editor that holds typing back gives no snapshot.
				if (onlyText is not null && (await PublishPendingEditsAsync(documentUri, token).ConfigureAwait(true)).Snapshot?.Content != onlyText)
					return RetryAnswer.Failed;

				if (!Store.TryGetSnapshot(documentUri, out DocumentSnapshot? snapshot))
					return RetryAnswer.Failed;

				var discarded = await _coordinator.DiscardAsync(new DocumentDiscardRequest(snapshot.Identity), token).ConfigureAwait(true);

				applied = discarded.StoreResult.Applied;

				return discarded.StoreResult.Outcome == DocumentMutationOutcome.OperationInProgress ? RetryAnswer.Busy : RetryAnswer.Done;
			},
			Task.Delay,
			cancellationToken).ConfigureAwait(true);

		if (!applied)
			return false;

		TextDropped?.Invoke(this, new DocumentDroppedEventArgs(documentUri));

		return true;
	}

	// The stamp that a save expects the file to have. A file that is gone (another program renamed or deleted it) has nothing to conflict with when the user saves text of their own, so
	// that save writes it. Not every other origin does: an automation save never recreates a file that the user deleted, and a clean document writes nothing. A folder that is gone too
	// (a removed drive) keeps the conflict, which offers Save As. A file that is there with another stamp is a conflict, and the user decides.
	private static FileStamp ExpectedStamp(DocumentSnapshot snapshot, DocumentSaveOrigin origin)
		=> origin == DocumentSaveOrigin.User && snapshot.IsDirty && snapshot.OnDiskStamp.Exists && IsGoneFromAnExistingFolder(snapshot.DocumentUri.LocalPath)
			? FileStamp.Missing
			: snapshot.OnDiskStamp;

	private static bool IsGoneFromAnExistingFolder(string? path)
		=> path is not null && !File.Exists(path) && Path.GetDirectoryName(path) is { } folder && Directory.Exists(folder);

	private static string Describe(DocumentSaveResult result)
		=> result.Failure is { } failure ? $"{result.Outcome} ({failure.Code}): {failure.Message}" : result.Outcome.ToString();

	/// <summary>
	/// Tells that the unsaved text of a document was dropped on purpose by something other than <see cref="DiscardAsync"/> (the user chose the file on
	/// disk over their text), so a draft of that text is deleted.
	/// </summary>
	/// <param name="documentUri">The document.</param>
	public void NotifyTextDropped(DocumentUri documentUri)
		=> TextDropped?.Invoke(this, new DocumentDroppedEventArgs(documentUri));

	/// <summary>
	/// Tells that a document was written to its file by something other than <see cref="SaveAsync"/> (the autosaver).
	/// </summary>
	/// <param name="documentUri">The document.</param>
	/// <param name="origin">Who saved it.</param>
	public void NotifySaved(DocumentUri documentUri, DocumentSaveOrigin origin)
		=> RaiseSaved(documentUri, origin);

	private void RaiseSaving(DocumentUri documentUri, DocumentSaveOrigin origin, string? destinationPath = null)
	{
		if (origin == DocumentSaveOrigin.User)
			Saving?.Invoke(this, new DocumentSavingEventArgs(documentUri, destinationPath));
	}

	private void RaiseSaved(DocumentUri documentUri, DocumentSaveOrigin origin)
		=> Saved?.Invoke(this, new DocumentSavedEventArgs(documentUri, origin));

	// A save that the user asked for (Save, Save As, Save with Encoding) settles a standing conflict of the typing first, because the question may have been put off and a view holds
	// its typing back until then; a save that nobody asked for (autosave) asks nothing.
	private async Task SettleViewConflictsAsync(DocumentUri documentUri, DocumentSaveOrigin origin, CancellationToken cancellationToken)
	{
		if (origin != DocumentSaveOrigin.User)
			return;

		foreach (DocumentTextViewBase view in _coordinator.GetAttachedViews(documentUri).OfType<DocumentTextViewBase>().Where(static view => view.HasConflict).ToList())
			await ResolveViewConflictAsync(view, cancellationToken).ConfigureAwait(true);
	}

	// A publication without a snapshot says why: the store does not track the document (it closed meanwhile), the caller canceled, or a view holds text back.
	private static DocumentSessionSaveResult NotPublished(DocumentViewCoordinatorPublicationResult published, CancellationToken cancellationToken)
	{
		// A canceled publication is the cancel of the caller, which a save reports as the exception of the token, not as an editor that holds text back.
		if (published.ViewSynchronization.Outcome == DocumentViewSynchronizationOutcome.Canceled)
			throw new OperationCanceledException(cancellationToken);

		return published.IsTracked
			? new DocumentSessionSaveResult(DocumentSessionSaveOutcome.HeldBack, "An editor holds text that it could not publish.")
			: new DocumentSessionSaveResult(DocumentSessionSaveOutcome.NotTracked, "The document is not open.");
	}
}
