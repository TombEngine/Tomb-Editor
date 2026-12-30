using Microsoft.Extensions.Logging;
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

namespace TombIDE.ScriptingStudio.Features.ChangeReview;

/// <summary>
/// The review of a proposed change: the user sees every changed line and chooses the hunks to apply. <see cref="ReviewAsync"/> puts the chosen ones into the open documents as one undo step, where they
/// stay unsaved, so the user saves them, or takes them back, as any change of their own.
/// </summary>
/// <remarks>
/// <para>
/// Nothing that the user did not see is applied. The change is split into the hunks of a line diff and every hunk is shown with all its lines (<see cref="ChangeReviewModel"/>); the
/// description of the change is one cleaned line after the facts, and the name of the undo step is the studio's own. After the answer, every document is opened as a tab first (a document
/// that cannot be opened refuses the whole change), the text of each is read again, and a document that is no longer the text that was reviewed refuses the whole change: a hunk never
/// lands on text it was not computed for.
/// </para>
/// </remarks>
internal sealed class ChangeReviewer(DocumentSession documents, IChangeReviewPrompt prompt, ChangeReviewTurn turn, ScriptWorkspace workspace, ILocalizationService localization, ILogger<ChangeReviewer> logger) : IChangeReviewer
{
	/// <summary>The most characters (UTF-16 units) of either text of a document that a review takes; about 2 MB.</summary>
	public const int MaxCharactersPerDocument = ScriptFileRules.MaxCharacters;

	/// <summary>The most lines of either text of a document that a review takes.</summary>
	public const int MaxLinesPerDocument = 50_000;

	/// <inheritdoc/>
	public async Task<ChangeChoice> ChooseAsync(ChangeProposal proposal, Func<DocumentUri, CancellationToken, Task<string?>> readText, CancellationToken cancellationToken)
	{
		(List<ReadProposal> proposals, ChangeRefusal? refusal) = await ReadAsync(proposal, readText, cancellationToken).ConfigureAwait(true);

		if (refusal is not null)
			return Refuse(refusal);

		ChangeChoice choice = await ShowAsync(proposal, proposals, readText, cancellationToken).ConfigureAwait(true);

		return choice.Refusal is { } hidden ? Refuse(hidden) : choice;
	}

	/// <inheritdoc/>
	public async Task<ChangeChoice> ReviewAsync(ChangeProposal proposal, Func<DocumentUri, CancellationToken, Task<string?>> readText, CancellationToken cancellationToken)
	{
		(List<ReadProposal> proposals, ChangeRefusal? refusal) = await ReadAsync(proposal, readText, cancellationToken).ConfigureAwait(true);

		if (refusal is not null)
			throw CreateException(refusal);

		// The next review begins when this change is in the documents, so it is made for their new texts.
		using IDisposable held = await turn.TakeAsync(cancellationToken).ConfigureAwait(true);

		ChangeChoice choice = await ShowAsync(proposal, proposals, readText, cancellationToken).ConfigureAwait(true);

		if (choice.Refusal is { } hidden)
			throw CreateException(hidden);

		if (choice.IsAccepted)
			await ApplyAsync(choice.Documents, ShownText.OneLine(proposal.Proposer), readText, cancellationToken).ConfigureAwait(true);

		return choice;
	}

	// The texts are read before the wait for another review. A review in front of this one can change a document, so the texts are read again after the wait.
	private async Task<(List<ReadProposal> Proposals, ChangeRefusal? Refusal)> ReadAsync(ChangeProposal proposal, Func<DocumentUri, CancellationToken, Task<string?>> readText, CancellationToken cancellationToken)
	{
		List<ReadProposal> proposals = [];

		foreach (ProposedText named in proposal.Documents)
		{
			// The document is the one that the workspace knows by its own spelling, so its tab, its buffer and its edit are found whatever spelling the proposal used. A path that is outside the
			// script folder, or leads out of it through a link, stays as it was named: the apply refuses it.
			DocumentUri uri = ScriptFolderPaths.TryGetDocument(workspace.ScriptFolder, named.DocumentUri, out DocumentUri? document, out _) ? document : named.DocumentUri;

			// Two spellings of one file come as two documents that are one here, and the same edit would land twice.
			if (proposals.Any(other => documents.IdentityPolicy.Comparer.Equals(other.DocumentUri, uri)))
				return ([], new ChangeRefusal(ChangeReviewProblem.DocumentNamedTwice, uri));

			string text = await readText(uri, cancellationToken).ConfigureAwait(true) ?? string.Empty;

			if (IsTooLarge(text) || IsTooLarge(named.Text))
				return ([], new ChangeRefusal(ChangeReviewProblem.TooLarge, uri));

			proposals.Add(new ReadProposal(uri, named.BaseText ?? text, named.Text));
		}

		return (proposals, null);
	}

	private static async Task<ChangeRefusal?> FindChangedAsync(List<ReadProposal> proposals, Func<DocumentUri, CancellationToken, Task<string?>> readText, CancellationToken cancellationToken)
	{
		foreach (ReadProposal proposal in proposals)
		{
			string now = await readText(proposal.DocumentUri, cancellationToken).ConfigureAwait(true) ?? string.Empty;

			if (!string.Equals(now, proposal.OldText, StringComparison.Ordinal))
				return new ChangeRefusal(ChangeReviewProblem.DocumentChanged, proposal.DocumentUri);
		}

		return null;
	}

	private async Task<ChangeChoice> ShowAsync(ChangeProposal proposal, List<ReadProposal> proposals, Func<DocumentUri, CancellationToken, Task<string?>> readText, CancellationToken cancellationToken)
	{
		if (await FindChangedAsync(proposals, readText, cancellationToken).ConfigureAwait(true) is { } changedBefore)
			return new ChangeChoice([]) { Refusal = changedBefore };

		// The templates of the hunk headers are read here, so the diffs, which run off the UI thread, touch no service of it.
		string[] templates = [localization["~TombIDE.ChangeReview.HunkInserted"], localization["~TombIDE.ChangeReview.HunkRemoved"], localization["~TombIDE.ChangeReview.HunkReplaced"]];
		List<DocumentChange> changes = [];

		// The diff of a large document takes seconds; it runs on the pool so that the window keeps answering in the meantime. It cannot be stopped, so a cancel leaves it behind.
		foreach ((DocumentUri uri, string oldText, string newText) in proposals)
		{
			string path = ShownText.Visible(DescribePath(uri));

			changes.Add(await Task.Run(() => DocumentChange.Create(uri, path, oldText, newText, (firstLine, removed, added) => DescribeHunk(templates, firstLine, removed, added)), cancellationToken).WaitAsync(cancellationToken).ConfigureAwait(true));
		}

		var texts = ChangeReviewTexts.Create(localization, ShownText.OneLine(proposal.Proposer), proposal.OffersToSave);
		var model = new ChangeReviewModel(texts, ShownText.OneLine(proposal.Description), changes) { OffersToSave = proposal.OffersToSave };

		// A proposal that changes nothing has nothing to review.
		if (model.HunkCount == 0)
			return new ChangeChoice(changes);

		// The user can have typed during the comparison, and is not asked about a text that is not there any more.
		if (await FindChangedAsync(proposals, readText, cancellationToken).ConfigureAwait(true) is { } changedMeanwhile)
			return new ChangeChoice([]) { Refusal = changedMeanwhile };

		cancellationToken.ThrowIfCancellationRequested();

		// Nothing is waited for between these questions and the window, so the answers are still right when it opens.
		if (prompt.IsBlocked || proposal.MayShow?.Invoke() == false)
			return new ChangeChoice([]) { Refusal = new ChangeRefusal(ChangeReviewProblem.NotShown) };

		bool isAccepted = await prompt.ShowAsync(model, cancellationToken).ConfigureAwait(true) && model.AcceptedCount > 0;

		if (!isAccepted)
			model.SetAll(false);

		return new ChangeChoice(changes) { IsAccepted = isAccepted, IsSaving = isAccepted && model.OffersToSave && model.IsSaving };
	}

	/// <summary>
	/// Tells whether a text is too long to be compared line by line.
	/// </summary>
	/// <param name="text">The text.</param>
	/// <returns><see langword="true"/> when a review of it is refused.</returns>
	public static bool IsTooLarge(string text)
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
	// apart and a file outside the folder does not pass for one inside.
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

	private async Task ApplyAsync(IReadOnlyList<DocumentChange> changes, string proposer, Func<DocumentUri, CancellationToken, Task<string?>> readText, CancellationToken cancellationToken)
	{
		List<DocumentChange> chosen = [.. changes.Where(static change => change.AcceptedCount > 0)];

		// The tabs that this apply opens itself: a refusal after they opened takes them closed again, and a tab that was open before is never touched.
		List<EditorTab> opened = [];

		try
		{
			await OpenAndApplyAsync(chosen, proposer, opened, readText, cancellationToken).ConfigureAwait(true);
		}
		catch (Exception)
		{
			await CloseUntouchedAsync(opened).ConfigureAwait(true);

			throw;
		}
	}

	private async Task OpenAndApplyAsync(List<DocumentChange> chosen, string proposer, List<EditorTab> opened, Func<DocumentUri, CancellationToken, Task<string?>> readText, CancellationToken cancellationToken)
	{
		// Every document is a tab before the edit, so the applier changes the text of a tab and writes no file. A document that cannot be opened refuses the whole change.
		foreach (DocumentChange change in chosen)
		{
			// The links are looked at again, as the user took time to review: a document that now leads elsewhere is not the one that was reviewed. A path that names no file would open as a
			// new empty document, which a change of an existing file never means.
			if (!ScriptFolderPaths.TryGetDocument(workspace.ScriptFolder, change.DocumentUri, out DocumentUri? document, out string? openPath) || !File.Exists(openPath))
				throw CreateException(new ChangeRefusal(ChangeReviewProblem.DocumentNotOpened, change.DocumentUri));

			if (!documents.IdentityPolicy.Comparer.Equals(document, change.DocumentUri))
				throw CreateException(new ChangeRefusal(ChangeReviewProblem.DocumentChanged, change.DocumentUri));

			bool wasOpen = documents.Layout.FindTab(change.DocumentUri) is not null;
			EditorTab? tab = await documents.OpenAsync(openPath, activate: false, editorId: TextStudioEditor.Id, cancellationToken: cancellationToken).ConfigureAwait(true);

			if (tab is not null && !wasOpen)
				opened.Add(tab);

			if (tab is null || documents.Layout.FindTab(change.DocumentUri) is null)
				throw CreateException(new ChangeRefusal(ChangeReviewProblem.DocumentNotOpened, change.DocumentUri));
		}

		// The text that the user reviewed must be the text that the edit goes into.
		foreach (DocumentChange change in chosen)
		{
			string current = await readText(change.DocumentUri, cancellationToken).ConfigureAwait(true) ?? string.Empty;

			if (!string.Equals(current, change.OldText, StringComparison.Ordinal))
				throw CreateException(new ChangeRefusal(ChangeReviewProblem.DocumentChanged, change.DocumentUri));
		}

		// From here on nothing cancels the edit: a cancel could end it between two documents.
		cancellationToken.ThrowIfCancellationRequested();

		var workspaceEdit = new WorkspaceEdit([.. chosen.Select(static change => new TextDocumentEdit(change.DocumentUri, [.. change.GetAcceptedEdits()]))]);
		DocumentEditResult result = await documents.ApplyEditAsync(workspaceEdit, localization.Format("~TombIDE.ChangeReview.UndoName", proposer), saveOpenCleanDocuments: false, CancellationToken.None).ConfigureAwait(true);

		if (!result.Succeeded)
		{
			logger.LogWarning("A proposed change could not be applied: {Failure}", result.Failure);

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

	private ChangeChoice Refuse(ChangeRefusal refusal)
	{
		Log(refusal);

		return new ChangeChoice([]) { Refusal = refusal };
	}

	private InvalidOperationException CreateException(ChangeRefusal refusal)
	{
		Log(refusal);

		string path = refusal.DocumentUri is { } uri ? DescribePath(uri) : string.Empty;

		return new InvalidOperationException(refusal.Problem switch
		{
			ChangeReviewProblem.TooLarge => localization.Format("~TombIDE.ChangeReview.TooLarge", path, MaxLinesPerDocument, MaxCharactersPerDocument / 1_000_000),
			ChangeReviewProblem.DocumentChanged => localization.Format("~TombIDE.ChangeReview.DocumentChanged", path),
			ChangeReviewProblem.DocumentNamedTwice => localization.Format("~TombIDE.ChangeReview.DocumentNamedTwice", path),
			ChangeReviewProblem.NotShown => localization["~TombIDE.ChangeReview.WindowOpen"],
			_ => localization.Format("~TombIDE.ChangeReview.DocumentNotOpened", path)
		});
	}

	private void Log(ChangeRefusal refusal)
		=> logger.LogWarning("A proposed change was refused: {Problem} for {Document}.", refusal.Problem, refusal.DocumentUri?.ToString() ?? "all documents");

	// The templates are inserted, removed and replaced, in that order.
	private static string DescribeHunk(string[] templates, int firstLine, int removed, int added)
		=> string.Format(CultureInfo.CurrentCulture, removed == 0 ? templates[0] : added == 0 ? templates[1] : templates[2], firstLine, removed, added);

	private sealed record ReadProposal(DocumentUri DocumentUri, string OldText, string NewText);
}
