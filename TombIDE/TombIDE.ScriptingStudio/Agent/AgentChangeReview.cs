using Microsoft.Extensions.Logging;
using Nickelony.CodeKit.Editor.Commands;
using Nickelony.CodeKit.LanguageFeatures.Editing;
using Nickelony.Toolkit.LocalPaths;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.ScriptingStudio.Documents;
using TombLib.Scripting.Wpf.Editor;
using TombLib.WPF.Services.Abstract;

namespace TombIDE.ScriptingStudio.Agent;

/// <summary>
/// The review of a change that an agent proposes (<c>editor.proposeChange</c>, plan T7, phases 9 and 10): the user sees every changed line, chooses the hunks to apply, and the chosen ones
/// go into the open documents as one undo step and stay unsaved, so the user saves them, or takes them back, as any change of their own.
/// </summary>
/// <remarks>
/// <para>
/// Nothing that the user did not see is applied. The change is split into the hunks of a line diff and every hunk is shown with all its lines (<see cref="AgentChangeModel"/>); the
/// description of the agent is one cleaned line after the facts, and the name of the undo step is the studio's own. After the answer, every document is opened as a tab first (a document
/// that cannot be opened refuses the whole change), the text of each is read again, and a document that is no longer the text that was reviewed refuses the whole change: a hunk never
/// lands on text it was not computed for. One change is reviewed at a time; a second proposal waits for the first.
/// </para>
/// </remarks>
internal sealed class AgentChangeReview(DocumentSession documents, IAgentChangePrompt prompt, ILocalizationService localization, ILogger<AgentChangeReview> logger)
{
	private readonly SemaphoreSlim _oneAtATime = new(1, 1);

	/// <summary>
	/// Shows the change and applies the hunks that the user chose.
	/// </summary>
	/// <param name="request">The change.</param>
	/// <param name="readText">Reads the text of a document as the user sees it now.</param>
	/// <param name="cancellationToken">A token that cancels the wait for the user.</param>
	/// <returns>What the user decided for each document.</returns>
	/// <exception cref="InvalidOperationException">A document could not be opened or changed while the change was under review, or the edit failed; nothing was applied.</exception>
	public async Task<IReadOnlyList<DocumentReviewDecision>> ReviewAsync(ChangeReviewRequest request, Func<DocumentUri, CancellationToken, Task<string?>> readText, CancellationToken cancellationToken)
	{
		await _oneAtATime.WaitAsync(cancellationToken).ConfigureAwait(true);

		try
		{
			return await ReviewCoreAsync(request, readText, cancellationToken).ConfigureAwait(true);
		}
		finally
		{
			_ = _oneAtATime.Release();
		}
	}

	private async Task<IReadOnlyList<DocumentReviewDecision>> ReviewCoreAsync(ChangeReviewRequest request, Func<DocumentUri, CancellationToken, Task<string?>> readText, CancellationToken cancellationToken)
	{
		List<AgentDocumentChange> changes = [];

		foreach (ProposedDocument proposal in request.Documents)
		{
			string old = await readText(proposal.DocumentUri, cancellationToken).ConfigureAwait(true) ?? string.Empty;
			string name = Path.GetFileName(proposal.DocumentUri.LocalPath) ?? proposal.DocumentUri.ToString();

			changes.Add(AgentDocumentChange.Create(proposal.DocumentUri, AgentText.Visible(name), old, proposal.Text, DescribeHunk));
		}

		var model = new AgentChangeModel(AgentText.OneLine(request.Title), changes);

		// A proposal that changes nothing has nothing to review.
		if (model.HunkCount == 0)
			return Decide(changes, applied: false);

		bool apply = await prompt.ShowAsync(model, cancellationToken).ConfigureAwait(true) && model.AcceptedCount > 0;

		if (!apply)
		{
			model.SetAll(false);

			return Decide(changes, applied: false);
		}

		await ApplyAsync(changes, readText, cancellationToken).ConfigureAwait(true);

		return Decide(changes, applied: true);
	}

	private async Task ApplyAsync(List<AgentDocumentChange> changes, Func<DocumentUri, CancellationToken, Task<string?>> readText, CancellationToken cancellationToken)
	{
		List<AgentDocumentChange> chosen = [.. changes.Where(static change => change.AcceptedCount > 0)];

		// Every document is a tab before the edit, so the applier changes the text of a tab and writes no file. A document that cannot be opened refuses the whole change.
		foreach (AgentDocumentChange change in chosen)
		{
			// A path that names no file would open as a new empty document, which a change of an existing file never means.
			if (change.DocumentUri.LocalPath is not { } path || !File.Exists(path) || await documents.OpenAsync(path, activate: false, editorId: TextStudioEditor.Id, cancellationToken: cancellationToken).ConfigureAwait(true) is null || documents.Layout.FindTab(change.DocumentUri) is null)
				throw Refuse("~TombIDE.Agent.Review.DocumentNotOpened", change);
		}

		// The text that the user reviewed must be the text that the edit goes into.
		foreach (AgentDocumentChange change in chosen)
		{
			string current = await readText(change.DocumentUri, cancellationToken).ConfigureAwait(true) ?? string.Empty;

			if (!string.Equals(current, change.OldText, StringComparison.Ordinal))
				throw Refuse("~TombIDE.Agent.Review.DocumentChanged", change);
		}

		var workspaceEdit = new WorkspaceEdit([.. chosen.Select(static change => new TextDocumentEdit(change.DocumentUri, [.. change.GetAcceptedEdits()]))]);
		DocumentEditResult result = await documents.ApplyEditAsync(workspaceEdit, localization["~TombIDE.Agent.Review.UndoName"], saveOpenCleanDocuments: false, cancellationToken).ConfigureAwait(true);

		if (!result.Succeeded)
		{
			logger.LogWarning("The change of an agent could not be applied: {Failure}", result.Failure);

			throw new InvalidOperationException(result.Failure ?? "The change could not be applied.");
		}
	}

	private InvalidOperationException Refuse(string key, AgentDocumentChange change)
	{
		logger.LogWarning("The change of an agent was refused: {Key} for {Document}.", key, change.DocumentUri);

		return new InvalidOperationException(localization.Format(key, change.FileName));
	}

	private string DescribeHunk(int firstLine, int removed, int added)
		=> removed == 0
			? localization.Format("~TombIDE.Agent.Review.HunkInserted", firstLine, removed, added)
			: added == 0
				? localization.Format("~TombIDE.Agent.Review.HunkRemoved", firstLine, removed, added)
				: localization.Format("~TombIDE.Agent.Review.HunkReplaced", firstLine, removed, added);

	// A change that was applied counts its accepted hunks as accepted and the rest as rejected; one that was not counts every hunk as rejected.
	private static List<DocumentReviewDecision> Decide(List<AgentDocumentChange> changes, bool applied)
		=> [.. changes.Select(change => new DocumentReviewDecision(change.DocumentUri, Accepted: applied ? change.AcceptedCount : 0, Rejected: change.Hunks.Count - (applied ? change.AcceptedCount : 0), Pending: 0))];
}
