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
	/// <param name="saveOpenCleanDocuments">Whether a document that a tab shows and that had no unsaved text before the edit is written to its file too (the finishing rule of the silent actions of ProjectMaster, as WinForms saved them).</param>
	/// <param name="cancellationToken">A token that cancels the apply.</param>
	/// <returns>What the edit did. A plan with an issue changes nothing; a replacement that fails keeps the documents replaced before it.</returns>
	/// <remarks>
	/// A document that a tab shows keeps its edited text unsaved (the user decides), unless <paramref name="saveOpenCleanDocuments"/> asks for the
	/// save of the ones that were clean: a document with unsaved text of the user is never written by an automation. A document that no tab shows is
	/// written to its file by the apply (an <see cref="DocumentSaveOrigin.Automation"/> save), and released again, so the store keeps no clean
	/// document that nobody sees.
	/// </remarks>
	public async Task<DocumentEditResult> ApplyEditAsync(WorkspaceEdit edit, string? description = null, bool saveOpenCleanDocuments = false, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(edit);
		ObjectDisposedException.ThrowIf(_isDisposed, this);

		// A file that a policy keeps read-only (the library of a language server) is never changed, whoever asks: the edit changes nothing.
		if (FindReadOnlyPath(edit) is { } readOnlyPath)
		{
			_logger.LogWarning("A workspace edit names the read-only file {Path}, so it was not applied.", readOnlyPath);

			return new DocumentEditResult(Succeeded: false, ChangedDocuments: 0, Failure: $"The edit names {Path.GetFileName(readOnlyPath)}, which is read-only, so it changed nothing.");
		}

		// Which documents a tab shows without unsaved text, before the edit changes them. An editor that did not publish its typing yet counts as unsaved text.
		HashSet<DocumentUri> openClean = new(Identity.Comparer);

		if (saveOpenCleanDocuments)
		{
			foreach (DocumentSnapshot snapshot in Store.GetSnapshots())
			{
				if (!IsModified(snapshot.DocumentUri) && _coordinator.GetAttachedViews(snapshot.DocumentUri).Count > 0)
					_ = openClean.Add(snapshot.DocumentUri);
			}
		}

		// The apply joins the group of the caller, so a named step wraps the group of the applier.
		using UndoGroup? group = description is null ? null : Undo.Tracker.BeginGroup(description);

		// The applier opens the closed files with one set of options. A game script that holds nothing but ASCII is Windows-1252 (T47a, OpenOptionsFor): opened with the
		// usual detection it would be taken for UTF-8 and the first accented letter of a replacement would be saved as two bytes. Those files are opened here first, with
		// their own options, and released again when the apply is done.
		List<DocumentUri> preOpened = await OpenClosedGameScriptsAsync(edit, cancellationToken).ConfigureAwait(true);

		WorkspaceEditApplyResult applied = await _applier.ApplyAsync(edit, cancellationToken).ConfigureAwait(true);

		// The views that show a changed document catch up on the dispatcher, and the one that holds the recording of a document puts its undo entry into the step then:
		// the call ends, and the saves below start, only after that, so a Ctrl+Z at once takes the whole edit back and a save never meets a view that is behind.
		await SettleViewsAsync().ConfigureAwait(true);

		// Whatever the apply wrote or opened is settled first, so a failure below does not leave a clean document tracked or a save unannounced.
		foreach (DocumentSnapshot committed in applied.CommittedDocuments)
		{
			RaiseSaved(committed.DocumentUri, DocumentSaveOrigin.Automation);

			if (applied.OpenedDocuments.Contains(committed.DocumentUri, Identity.Comparer))
				await ReleaseAsync(committed.DocumentUri, CancellationToken.None).ConfigureAwait(true);
		}

		foreach (DocumentUri opened in preOpened)
		{
			if (_coordinator.GetAttachedViews(opened).Count == 0 && !IsModified(opened))
				await ReleaseAsync(opened, CancellationToken.None).ConfigureAwait(true);
		}

		// The open documents that were clean are written as automation saves, after a completed replacement only (a file never holds half of an edit).
		List<string> unsaved = [];

		if (openClean.Count > 0 && applied.Replacement is { Outcome: DocumentReplacementOutcome.Completed } replacement)
		{
			foreach (DocumentUri cleanDocument in replacement.ChangedDocumentUris.Where(openClean.Contains))
			{
				DocumentSaveResult saved = await SaveAsync(cleanDocument, DocumentSaveOrigin.Automation, CancellationToken.None).ConfigureAwait(true);

				// An editor that was still publishing the change answers "held back": once more after it settled.
				if (saved.Outcome == DocumentSaveOutcome.HeldBack)
				{
					await SettleViewsAsync().ConfigureAwait(true);
					saved = await SaveAsync(cleanDocument, DocumentSaveOrigin.Automation, CancellationToken.None).ConfigureAwait(true);
				}

				if (!saved.Succeeded)
				{
					_logger.LogWarning("A workspace edit changed the open document {Document}, which could not be saved: {Reason}", cleanDocument, saved.Reason ?? saved.Outcome.ToString());
					unsaved.Add($"{NameOf(cleanDocument)} ({saved.Reason ?? saved.Outcome.ToString()})");
				}
			}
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

			return new DocumentEditResult(Succeeded: false, ChangedDocuments: 0, Failure: $"The edit cannot be applied: {issue.Kind} in {NameOf(issue.DocumentUri)}.");
		}

		DocumentReplacementResult? replaced = applied.Replacement;
		int changed = replaced?.ChangedDocumentUris.Count ?? 0;

		if (replaced is not null && replaced.Outcome != DocumentReplacementOutcome.Completed)
		{
			_logger.LogWarning("A workspace edit was applied to {Count} documents only: {Message}", changed, replaced.Failure?.Message);

			return new DocumentEditResult(Succeeded: false, ChangedDocuments: changed, Failure: $"The edit was applied to {changed} document(s) only: {replaced.Failure?.Message}");
		}

		if (applied.FailedCommits.Count > 0 || unsaved.Count > 0)
		{
			string names = string.Join(", ", applied.FailedCommits.Keys.Select(NameOf).Concat(unsaved));

			_logger.LogWarning("A workspace edit changed documents that could not be written: {Documents}.", names);

			return new DocumentEditResult(Succeeded: false, ChangedDocuments: changed, Failure: $"The edit changed {names}, which could not be saved.");
		}

		return new DocumentEditResult(Succeeded: true, ChangedDocuments: changed);
	}

	// The documents of an edit that are in no tab and not in the store, and that are game scripts: opened with the options of their path.
	private async Task<List<DocumentUri>> OpenClosedGameScriptsAsync(WorkspaceEdit edit, CancellationToken cancellationToken)
	{
		List<DocumentUri> opened = [];

		foreach (DocumentUri uri in edit.DocumentEdits.Select(static change => change.DocumentUri).Distinct(Identity.Comparer))
		{
			if (uri.LocalPath is not { } path || Store.TryGetSnapshot(uri, out _) || !_formats.IsGameScript(path) || !File.Exists(path))
				continue;

			DocumentViewCoordinatorOpenResult result = await _coordinator.OpenAsync(path, OpenOptionsFor(path), cancellationToken).ConfigureAwait(true);

			if (result.Snapshot is not null)
				opened.Add(uri);
		}

		return opened;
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
		ArgumentNullException.ThrowIfNull(isReadOnly);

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
				RenameFile rename => [rename.OldUri, rename.NewUri],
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
