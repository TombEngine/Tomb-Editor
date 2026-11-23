using Microsoft.Extensions.Logging;
using Nickelony.CodeKit.Documents;
using Nickelony.CodeKit.Documents.Replacement;
using Nickelony.CodeKit.Documents.Views.Editing;
using Nickelony.CodeKit.LanguageFeatures.Editing;
using Nickelony.Toolkit.Undo;
using System;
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
	/// <param name="cancellationToken">A token that cancels the apply.</param>
	/// <returns>What the edit did. A plan with an issue changes nothing; a replacement that fails keeps the documents replaced before it.</returns>
	/// <remarks>
	/// A document that a tab shows keeps its edited text unsaved (the user decides). A document that no tab shows is written to its file by the
	/// apply (an <see cref="DocumentSaveOrigin.Automation"/> save), and released again, so the store keeps no clean document that nobody sees.
	/// </remarks>
	public async Task<DocumentEditResult> ApplyEditAsync(WorkspaceEdit edit, string? description = null, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(edit);
		ObjectDisposedException.ThrowIf(_isDisposed, this);

		// The apply joins the group of the caller, so a named step wraps the group of the applier.
		using UndoGroup? group = description is null ? null : Undo.Tracker.BeginGroup(description);

		WorkspaceEditApplyResult applied = await _applier.ApplyAsync(edit, cancellationToken).ConfigureAwait(true);

		// Whatever the apply wrote or opened is settled first, so a failure below does not leave a clean document tracked or a save unannounced.
		foreach (DocumentSnapshot committed in applied.CommittedDocuments)
		{
			RaiseSaved(committed.DocumentUri, DocumentSaveOrigin.Automation);

			if (applied.OpenedDocuments.Contains(committed.DocumentUri, Identity.Comparer))
				await ReleaseAsync(committed.DocumentUri, CancellationToken.None).ConfigureAwait(true);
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

		if (applied.FailedCommits.Count > 0)
		{
			string names = string.Join(", ", applied.FailedCommits.Keys.Select(NameOf));

			_logger.LogWarning("A workspace edit changed documents that could not be written: {Documents}.", names);

			return new DocumentEditResult(Succeeded: false, ChangedDocuments: changed, Failure: $"The edit changed {names}, which could not be saved.");
		}

		return new DocumentEditResult(Succeeded: true, ChangedDocuments: changed);
	}
}
