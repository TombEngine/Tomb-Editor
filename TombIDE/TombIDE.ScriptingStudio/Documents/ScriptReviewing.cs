using Nickelony.CodeKit.LanguageFeatures.Editing;
using Nickelony.Toolkit.LocalPaths;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.ScriptingStudio.Features.ChangeReview;
using TombIDE.ScriptingStudio.Hosting;

namespace TombIDE.ScriptingStudio.Documents;

/// <summary>
/// Shows an edit of script files to the user, who chooses the parts of it, and makes the edit that is left. <see cref="ScriptEditing"/> makes that one as any other.
/// </summary>
/// <param name="editing">Checks the edits.</param>
/// <param name="reviewer">Shows the changes.</param>
/// <param name="files">Reads the texts.</param>
internal sealed class ScriptReviewing(ScriptEditing editing, IChangeReviewer reviewer, ScriptFileRules files) : IStudioStopStep
{
	private readonly CancellationTokenSource _stopping = new();

	/// <inheritdoc/>
	/// <remarks>The window goes first, before anything that it is about.</remarks>
	public StudioStage Stage => StudioStage.Load;

	/// <summary>
	/// Tells whether an edit can be shown, and changes nothing.
	/// </summary>
	/// <param name="edit">The edit.</param>
	/// <param name="cancellationToken">A token that cancels the check.</param>
	/// <returns>The report; <see cref="StudioScriptEditReport.IsChanged"/> says whether there is something to show.</returns>
	public async Task<StudioScriptEditReport> CheckAsync(StudioScriptEdit edit, CancellationToken cancellationToken)
	{
		ScriptEditPlan plan = await PlanAsync(edit, cancellationToken).ConfigureAwait(true);

		return plan.Refusal ?? new StudioScriptEditReport(StudioScriptEditProblem.None) { IsChanged = plan.Changes.Count > 0 };
	}

	/// <summary>
	/// Shows an edit to the user.
	/// </summary>
	/// <param name="edit">The edit, whose title describes it.</param>
	/// <param name="proposer">Who proposes the edit, in the language of the user.</param>
	/// <param name="offersToSave">Whether the user can choose to have the files saved.</param>
	/// <param name="cancellationToken">A token that closes the window.</param>
	/// <returns>What the user chose.</returns>
	/// <exception cref="OperationCanceledException">The token was canceled.</exception>
	public async Task<StudioScriptReview> AskAsync(StudioScriptEdit edit, string proposer, bool offersToSave, CancellationToken cancellationToken)
	{
		ScriptEditPlan plan = await PlanAsync(edit, cancellationToken).ConfigureAwait(true);

		if (plan.Refusal is { } refusal)
			return new StudioScriptReview(refusal);

		if (plan.Changes.Count == 0)
			return new StudioScriptReview(new StudioScriptEditReport(StudioScriptEditProblem.None));

		// A text that the user changes before the window is there is another one than the plan was made for.
		ProposedText[] texts = [.. plan.FormerScripts.Select(script => new ProposedText(DocumentUri.FromLocalPath(script.Key), plan.Texts[script.Key]) { BaseText = script.Value.Text })];
		using CancellationTokenSource closing = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _stopping.Token);
		ChangeChoice choice;

		try
		{
			choice = await reviewer.ChooseAsync(new ChangeProposal(proposer, edit.Title, texts) { OffersToSave = offersToSave }, ReadTextAsync, closing.Token).ConfigureAwait(true);
		}
		catch (OperationCanceledException) when (_stopping.IsCancellationRequested && !cancellationToken.IsCancellationRequested)
		{
			return new StudioScriptReview(new StudioScriptEditReport(StudioScriptEditProblem.Closed));
		}

		cancellationToken.ThrowIfCancellationRequested();

		if (_stopping.IsCancellationRequested)
			return new StudioScriptReview(new StudioScriptEditReport(StudioScriptEditProblem.Closed));

		if (choice.Refusal is { } refused)
			return new StudioScriptReview(Report(refused.Problem == ChangeReviewProblem.TooLarge ? StudioScriptEditProblem.TooLong : StudioScriptEditProblem.Changed, edit, refused.DocumentUri.LocalPath!));

		if (!choice.IsAccepted)
			return new StudioScriptReview(new StudioScriptEditReport(StudioScriptEditProblem.Declined));

		return new StudioScriptReview(new StudioScriptEditReport(StudioScriptEditProblem.None) { IsChanged = true })
		{
			Edit = new StudioScriptEdit(edit.Title, [.. choice.Documents.SelectMany(GetChosen)]) { Origin = edit.Origin, LeavesUnsaved = !choice.IsSaving },
			Files = [.. choice.Documents.Select(static document => new StudioReviewedScript(document.DocumentUri.LocalPath!, document.AcceptedCount, document.Hunks.Count - document.AcceptedCount))]
		};
	}

	/// <summary>
	/// Closes the window that is open. Nothing is shown any more.
	/// </summary>
	/// <param name="cancellationToken">Not used, because nothing is waited for.</param>
	/// <returns>A completed task.</returns>
	public Task StopAsync(CancellationToken cancellationToken)
	{
		_stopping.Cancel();

		return Task.CompletedTask;
	}

	private async Task<ScriptEditPlan> PlanAsync(StudioScriptEdit edit, CancellationToken cancellationToken)
	{
		for (int index = 0; index < edit.Changes.Count; index++)
		{
			if (edit.Changes[index] is not (StudioReplaceText or StudioSetText))
				return new ScriptEditPlan { Refusal = new StudioScriptEditReport(StudioScriptEditProblem.NotReviewable) { Change = index, Path = edit.Changes[index].Path } };
		}

		ScriptEditPlan plan = await editing.PlanAsync(edit with { LeavesUnsaved = true }, cancellationToken).ConfigureAwait(true);

		return plan.FormerScripts.FirstOrDefault(script => ChangeReviewer.IsTooLarge(script.Value.Text) || ChangeReviewer.IsTooLarge(plan.Texts[script.Key])).Key is { } tooLong
			? new ScriptEditPlan { Refusal = Report(StudioScriptEditProblem.TooLong, edit, tooLong) }
			: plan;
	}

	private StudioScriptEditReport Report(StudioScriptEditProblem problem, StudioScriptEdit edit, string path)
		=> new(problem)
		{
			Change = edit.Changes.Select(static (change, index) => (change, index)).Where(entry => string.Equals(files.FindScript(entry.change.Path), path, StringComparison.OrdinalIgnoreCase)).Select(static entry => (int?)entry.index).FirstOrDefault(),
			Path = files.Relative(path)
		};

	private static IEnumerable<StudioScriptChange> GetChosen(DocumentChange document)
	{
		long revision = TextRevision.Of(document.OldText);

		foreach (TextEdit part in document.GetAcceptedEdits())
			yield return new StudioReplaceText(document.DocumentUri.LocalPath!, part.Range, part.NewText, revision);
	}

	private async Task<string?> ReadTextAsync(DocumentUri uri, CancellationToken cancellationToken)
		=> uri.LocalPath is { } path ? (await files.ReadAsync(path, cancellationToken).ConfigureAwait(true)).File?.Text : null;
}
