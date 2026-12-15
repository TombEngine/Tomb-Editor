using Microsoft.Extensions.Logging;
using Nickelony.CodeKit.Editor.Commands;
using Nickelony.CodeKit.LanguageFeatures.Editing;
using Nickelony.Toolkit.EditorGroups;
using Nickelony.Toolkit.LocalPaths;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.ScriptingStudio.Documents;
using TombLib.Scripting;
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
internal sealed class AgentChangeReview(DocumentSession documents, IAgentChangePrompt prompt, ScriptWorkspace workspace, ILocalizationService localization, ILogger<AgentChangeReview> logger)
{
	/// <summary>The most characters (UTF-16 units) of either text of a document that a review takes; about 2 MB.</summary>
	public const int MaxCharactersPerDocument = 2_000_000;

	/// <summary>The most lines of either text of a document that a review takes.</summary>
	public const int MaxLinesPerDocument = 50_000;

	private readonly SemaphoreSlim _oneAtATime = new(1, 1);

	/// <summary>
	/// Shows the change and applies the hunks that the user chose.
	/// </summary>
	/// <param name="request">The change.</param>
	/// <param name="readText">Reads the text of a document as the user sees it now.</param>
	/// <param name="cancellationToken">A token that cancels the wait for the user.</param>
	/// <returns>What the user decided for each document.</returns>
	/// <exception cref="InvalidOperationException">A document could not be opened or changed while the change was under review, a document is too large to review, or the edit failed; nothing was applied.</exception>
	public async Task<IReadOnlyList<DocumentReviewDecision>> ReviewAsync(ChangeReviewRequest request, Func<DocumentUri, CancellationToken, Task<string?>> readText, CancellationToken cancellationToken)
	{
		// The library built the proposed text from the text that the document had when it read it, which is the text that is read here, before the wait for another review. A review in front
		// of this one can change the document, so the text is read again after the wait and a difference refuses the change (phase 10 part A review 2).
		List<(ProposedDocument Proposal, string OldText)> proposals = [];

		foreach (ProposedDocument named in request.Documents)
		{
			// The document is the one that the workspace knows by its own spelling, so its tab, its buffer and its edit are found whatever spelling the agent used. A path that is outside the
			// script folder, or leads out of it through a link, stays as it was named: the reading of the commands refuses it before it gets here, and the apply refuses it again.
			ProposedDocument proposal = AgentCommands.TryGetScriptDocument(workspace.ScriptFolder, named.DocumentUri, out DocumentUri? document, out _) ? named with { DocumentUri = document } : named;
			// The library groups the edits by the path that the agent named, so two spellings of one file come as two documents that are one here, and the same edit would land twice.
			if (proposals.Any(other => documents.IdentityPolicy.Comparer.Equals(other.Proposal.DocumentUri, proposal.DocumentUri)))
				throw Refuse("~TombIDE.Agent.Review.DocumentNamedTwice", proposal.DocumentUri);

			string oldText = await readText(proposal.DocumentUri, cancellationToken).ConfigureAwait(true) ?? string.Empty;

			RefuseWhenTooLarge(proposal, oldText);
			proposals.Add((proposal, oldText));
		}

		await _oneAtATime.WaitAsync(cancellationToken).ConfigureAwait(true);

		try
		{
			foreach ((ProposedDocument proposal, string oldText) in proposals)
			{
				string now = await readText(proposal.DocumentUri, cancellationToken).ConfigureAwait(true) ?? string.Empty;

				if (!string.Equals(now, oldText, StringComparison.Ordinal))
					throw Refuse("~TombIDE.Agent.Review.DocumentChanged", proposal.DocumentUri);
			}

			return await ReviewCoreAsync(request, proposals, readText, cancellationToken).ConfigureAwait(true);
		}
		finally
		{
			_ = _oneAtATime.Release();
		}
	}

	private async Task<IReadOnlyList<DocumentReviewDecision>> ReviewCoreAsync(
		ChangeReviewRequest request,
		List<(ProposedDocument Proposal, string OldText)> proposals,
		Func<DocumentUri, CancellationToken, Task<string?>> readText,
		CancellationToken cancellationToken)
	{
		// The templates of the hunk headers are read here, so the diffs, which run off the UI thread, touch no service of it.
		string[] templates = [localization["~TombIDE.Agent.Review.HunkInserted"], localization["~TombIDE.Agent.Review.HunkRemoved"], localization["~TombIDE.Agent.Review.HunkReplaced"]];
		List<AgentDocumentChange> changes = [];

		// The diff of a large document takes seconds; it runs on the pool so that the window keeps answering while the agent waits (phase 10 part A review 3).
		foreach ((ProposedDocument proposal, string oldText) in proposals)
		{
			DocumentUri uri = proposal.DocumentUri;
			string path = AgentText.Visible(DescribePath(uri));
			string text = proposal.Text;

			changes.Add(await Task.Run(() => AgentDocumentChange.Create(uri, path, oldText, text, (firstLine, removed, added) => DescribeHunk(templates, firstLine, removed, added)), cancellationToken).ConfigureAwait(true));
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

	// A proposal over the size that the window can take is refused with the reason, so the agent splits it (phase 10 part A review 3).
	private void RefuseWhenTooLarge(ProposedDocument proposal, string oldText)
	{
		if (!IsTooLarge(oldText) && !IsTooLarge(proposal.Text))
			return;

		logger.LogWarning("The change of an agent was refused as too large: {Document}.", proposal.DocumentUri);

		throw new InvalidOperationException(localization.Format("~TombIDE.Agent.Review.TooLarge", DescribePath(proposal.DocumentUri), MaxLinesPerDocument, MaxCharactersPerDocument / 1_000_000));
	}

	private static bool IsTooLarge(string text)
	{
		if (text.Length > MaxCharactersPerDocument)
			return true;

		int lines = 1;

		foreach (char c in text)
		{
			if (c == '\n' && ++lines > MaxLinesPerDocument)
				return true;
		}

		return false;
	}

	// The path of a document as the review shows it: relative to the script folder, or the whole path for a file that is not below it, so two files of one name in two folders are told
	// apart and a file outside the folder does not pass for one inside (phase 10 part A review 6).
	private string DescribePath(DocumentUri uri)
	{
		if (uri.LocalPath is not { } path)
			return uri.ToString();

		try
		{
			string full = Path.GetFullPath(path);
			string relative = Path.GetRelativePath(Path.GetFullPath(workspace.ScriptFolder), full);

			return Path.IsPathRooted(relative) || relative == ".." || relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal) ? full : relative;
		}
		catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
		{
			return path;
		}
	}

	private async Task ApplyAsync(List<AgentDocumentChange> changes, Func<DocumentUri, CancellationToken, Task<string?>> readText, CancellationToken cancellationToken)
	{
		List<AgentDocumentChange> chosen = [.. changes.Where(static change => change.AcceptedCount > 0)];

		// The tabs that this apply opens itself: a refusal after they opened takes them closed again, and a tab that was open before is never touched.
		List<EditorTab> opened = [];

		try
		{
			await OpenAndApplyAsync(chosen, opened, readText, cancellationToken).ConfigureAwait(true);
		}
		catch (Exception)
		{
			await CloseUntouchedAsync(opened).ConfigureAwait(true);

			throw;
		}
	}

	private async Task OpenAndApplyAsync(List<AgentDocumentChange> chosen, List<EditorTab> opened, Func<DocumentUri, CancellationToken, Task<string?>> readText, CancellationToken cancellationToken)
	{
		// Every document is a tab before the edit, so the applier changes the text of a tab and writes no file. A document that cannot be opened refuses the whole change.
		foreach (AgentDocumentChange change in chosen)
		{
			// The links are looked at again, as the user took time to review: a document that now leads elsewhere is not the one that was reviewed. A path that names no file would open as a
			// new empty document, which a change of an existing file never means.
			if (!AgentCommands.TryGetScriptDocument(workspace.ScriptFolder, change.DocumentUri, out DocumentUri? document, out string? openPath) || !File.Exists(openPath))
				throw Refuse("~TombIDE.Agent.Review.DocumentNotOpened", change.DocumentUri);

			if (!documents.IdentityPolicy.Comparer.Equals(document, change.DocumentUri))
				throw Refuse("~TombIDE.Agent.Review.DocumentChanged", change.DocumentUri);

			bool wasOpen = documents.Layout.FindTab(change.DocumentUri) is not null;
			EditorTab? tab = await documents.OpenAsync(openPath, activate: false, editorId: TextStudioEditor.Id, cancellationToken: cancellationToken).ConfigureAwait(true);

			if (tab is not null && !wasOpen)
				opened.Add(tab);

			if (tab is null || documents.Layout.FindTab(change.DocumentUri) is null)
				throw Refuse("~TombIDE.Agent.Review.DocumentNotOpened", change.DocumentUri);
		}

		// The text that the user reviewed must be the text that the edit goes into.
		foreach (AgentDocumentChange change in chosen)
		{
			string current = await readText(change.DocumentUri, cancellationToken).ConfigureAwait(true) ?? string.Empty;

			if (!string.Equals(current, change.OldText, StringComparison.Ordinal))
				throw Refuse("~TombIDE.Agent.Review.DocumentChanged", change.DocumentUri);
		}

		var workspaceEdit = new WorkspaceEdit([.. chosen.Select(static change => new TextDocumentEdit(change.DocumentUri, [.. change.GetAcceptedEdits()]))]);
		DocumentEditResult result = await documents.ApplyEditAsync(workspaceEdit, localization["~TombIDE.Agent.Review.UndoName"], saveOpenCleanDocuments: false, cancellationToken).ConfigureAwait(true);

		if (!result.Succeeded)
		{
			logger.LogWarning("The change of an agent could not be applied: {Failure}", result.Failure);

			throw new InvalidOperationException(result.Failure ?? "The change could not be applied.");
		}
	}

	// A tab that the apply opened and that nothing changed goes again; one that holds a change stays, because the user would lose it.
	private async Task CloseUntouchedAsync(List<EditorTab> opened)
	{
		List<EditorTab> untouched = [.. opened.Where(tab => documents.Layout.FindTab(tab.DocumentUri) is not null && !documents.IsModified(tab.DocumentUri))];

		if (untouched.Count > 0)
			_ = await documents.Closer.CloseAsync(untouched).ConfigureAwait(true);
	}

	private InvalidOperationException Refuse(string key, DocumentUri uri)
	{
		logger.LogWarning("The change of an agent was refused: {Key} for {Document}.", key, uri);

		return new InvalidOperationException(localization.Format(key, DescribePath(uri)));
	}

	// The templates are inserted, removed and replaced, in that order.
	private static string DescribeHunk(string[] templates, int firstLine, int removed, int added)
		=> string.Format(CultureInfo.CurrentCulture, removed == 0 ? templates[0] : added == 0 ? templates[1] : templates[2], firstLine, removed, added);

	// A change that was applied counts its accepted hunks as accepted and the rest as rejected; one that was not counts every hunk as rejected.
	private static List<DocumentReviewDecision> Decide(List<AgentDocumentChange> changes, bool applied)
		=> [.. changes.Select(change => new DocumentReviewDecision(change.DocumentUri, AcceptedCount: applied ? change.AcceptedCount : 0, RejectedCount: change.Hunks.Count - (applied ? change.AcceptedCount : 0), PendingCount: 0))];
}
