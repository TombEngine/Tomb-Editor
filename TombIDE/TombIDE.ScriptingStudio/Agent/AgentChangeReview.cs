using Microsoft.Extensions.Logging;
using Nickelony.CodeKit.Editor.Commands;
using Nickelony.CodeKit.LanguageFeatures.Editing;
using Nickelony.CodeKit.Text;
using Nickelony.Toolkit.LocalPaths;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.ScriptingStudio.Documents;
using TombLib.Workbench.Dialogs;
using TombLib.WPF.Services.Abstract;

namespace TombIDE.ScriptingStudio.Agent;

/// <summary>
/// The review of a change that an agent proposes (<c>editor.proposeChange</c>, plan T7, phase 9): the user sees what changes in each document, and applies the whole change or rejects it.
/// An applied change goes into the open documents as one undo step and stays unsaved, so the user saves it, or takes it back, as any change of their own.
/// </summary>
/// <remarks>
/// <para>
/// The review is one question about the whole change (yes or no) and not one about each hunk. The library offers a review over the open documents with a mark for each hunk in the
/// gutter; that is a larger piece of window and is left to the polish phase (plan phase 10). The decision that the command reports to the agent counts the changed region of each
/// document as one hunk, so an agent learns that the document was kept as proposed or left alone.
/// </para>
/// <para>
/// A document that no tab shows is opened first, so the change is a change of an open document: the review never writes a file that the user did not see.
/// </para>
/// </remarks>
internal sealed class AgentChangeReview(DocumentSession documents, IMessageBoxService messages, ILocalizationService localization, ILogger<AgentChangeReview> logger)
{
	private const int PreviewLines = 6;

	/// <summary>
	/// Shows the change and applies it when the user agrees.
	/// </summary>
	/// <param name="request">The change.</param>
	/// <param name="readText">Reads the text of a document as the user sees it now.</param>
	/// <param name="cancellationToken">A token that cancels the wait for the user.</param>
	/// <returns>What the user decided for each document.</returns>
	public async Task<IReadOnlyList<DocumentReviewDecision>> ReviewAsync(ChangeReviewRequest request, Func<DocumentUri, CancellationToken, Task<string?>> readText, CancellationToken cancellationToken)
	{
		List<(ProposedDocument Proposal, string Old, TextEdit Edit, string Preview, int Lines)> changes = [];

		foreach (ProposedDocument proposal in request.Documents)
		{
			string old = await readText(proposal.DocumentUri, cancellationToken).ConfigureAwait(true) ?? string.Empty;
			(TextEdit edit, string preview, int lines) = Diff(old, proposal.Text);

			changes.Add((proposal, old, edit, preview, lines));
		}

		var text = new StringBuilder(localization["~TombIDE.Agent.Review.Intro"]).AppendLine().AppendLine();

		foreach ((ProposedDocument proposal, _, _, string preview, int lines) in changes)
		{
			_ = text.AppendLine(localization.Format("~TombIDE.Agent.Review.ChangedDocument", Path.GetFileName(proposal.DocumentUri.LocalPath) ?? proposal.DocumentUri.ToString(), lines));
			_ = text.AppendLine(preview);
		}

		bool apply = await messages.ConfirmAsync($"{request.Title}{Environment.NewLine}{Environment.NewLine}{text}", localization["~TombIDE.Agent.Review.Caption"], isRisky: false, cancellationToken).ConfigureAwait(true);

		if (!apply)
			return [.. changes.Select(static change => new DocumentReviewDecision(change.Proposal.DocumentUri, Accepted: 0, Rejected: 1, Pending: 0))];

		// Every document is open before the edit, so the applier changes the text of a tab and writes no file.
		foreach ((ProposedDocument proposal, _, _, _, _) in changes)
		{
			if (proposal.DocumentUri.LocalPath is { } path)
				_ = await documents.OpenAsync(path, activate: false, editorId: TextStudioEditor.Id, cancellationToken: cancellationToken).ConfigureAwait(true);
		}

		var workspaceEdit = new WorkspaceEdit([.. changes.Select(static change => new TextDocumentEdit(change.Proposal.DocumentUri, [change.Edit]))]);
		DocumentEditResult result = await documents.ApplyEditAsync(workspaceEdit, request.Title, saveOpenCleanDocuments: false, cancellationToken).ConfigureAwait(true);

		if (!result.Succeeded)
		{
			logger.LogWarning("The change of an agent could not be applied: {Failure}", result.Failure);

			throw new InvalidOperationException(result.Failure ?? "The change could not be applied.");
		}

		return [.. changes.Select(static change => new DocumentReviewDecision(change.Proposal.DocumentUri, Accepted: 1, Rejected: 0, Pending: 0))];
	}

	// The smallest edit that turns one text into the other (the lines in common at the start and at the end stay), and a few changed lines to show.
	private static (TextEdit Edit, string Preview, int Lines) Diff(string oldText, string newText)
	{
		int prefix = 0;
		int limit = Math.Min(oldText.Length, newText.Length);

		while (prefix < limit && oldText[prefix] == newText[prefix])
			prefix++;

		// Back to the start of the line, so an edit is a change of whole lines.
		while (prefix > 0 && oldText[prefix - 1] != '\n')
			prefix--;

		int suffix = 0;

		while (suffix < limit - prefix && oldText[^(suffix + 1)] == newText[^(suffix + 1)])
			suffix++;

		// Forward to the start of a line: the first character of the kept tail is the first of its line.
		while (suffix > 0 && oldText[^(suffix + 1)] != '\n')
			suffix--;

		string removed = oldText[prefix..(oldText.Length - suffix)];
		string added = newText[prefix..(newText.Length - suffix)];

		TextPosition start = PositionOf(oldText, prefix);
		TextPosition end = PositionOf(oldText, oldText.Length - suffix);

		string[] removedLines = SplitLines(removed);
		string[] addedLines = SplitLines(added);
		var preview = new StringBuilder();

		foreach (string line in removedLines.Take(PreviewLines))
			_ = preview.Append("- ").AppendLine(line);

		foreach (string line in addedLines.Take(PreviewLines))
			_ = preview.Append("+ ").AppendLine(line);

		if (removedLines.Length > PreviewLines || addedLines.Length > PreviewLines)
			_ = preview.AppendLine("...");

		return (new TextEdit(new TextPositionRange(start, end), added), preview.ToString().TrimEnd(), Math.Max(removedLines.Length, addedLines.Length));
	}

	private static string[] SplitLines(string text)
		=> text.Length == 0 ? [] : text.TrimEnd('\r', '\n').Split('\n').Select(static line => line.TrimEnd('\r')).ToArray();

	private static TextPosition PositionOf(string text, int offset)
	{
		int line = 0;
		int lineStart = 0;

		for (int i = 0; i < offset; i++)
		{
			if (text[i] == '\n')
			{
				line++;
				lineStart = i + 1;
			}
		}

		return new TextPosition(line, offset - lineStart);
	}
}
