using Nickelony.Toolkit.AsyncCoordination.Threading;
using Nickelony.Toolkit.Localization;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.Extensions;
using TombIDE.Presentation.Shell;
using TombIDE.ScriptingStudio.Hosting;
using TombLib.Extensions;
using TombLib.Extensions.Hosting;

namespace TombIDE.ExtensionHosting;

/// <summary>
/// Changes the script files of the open projects for one extension.
/// </summary>
/// <param name="extension">The extension.</param>
/// <param name="shell">Holds the open projects.</param>
/// <param name="studios">Finds the script editors.</param>
/// <param name="opening">Knows what a project is in the middle of.</param>
/// <param name="text">The texts.</param>
/// <param name="dispatcher">The dispatcher of the UI thread, or <see langword="null"/> to work on the thread of the caller.</param>
internal sealed class ScriptEdits(ExtensionManifest extension, ShellViewModel shell, OpenStudios studios, ProjectOpening opening, Localizer text, IUiDispatcher? dispatcher = null) : IScriptEdits
{
	/// <inheritdoc/>
	public Task<ScriptEditOutcome> ApplyAsync(ScriptEdit edit, CancellationToken cancellationToken = default)
		=> RunAsync(edit, (scripts, copy) => scripts.EditAsync(copy, cancellationToken), cancellationToken);

	/// <inheritdoc/>
	public Task<ScriptEditOutcome> CheckAsync(ScriptEdit edit, CancellationToken cancellationToken = default)
		=> RunAsync(edit, (scripts, copy) => scripts.CheckEditAsync(copy, cancellationToken), cancellationToken);

	/// <inheritdoc/>
	public Task<ScriptEditOutcome> DeleteAsync(ProjectId project, string fileName, CancellationToken cancellationToken = default)
	{
		ArgumentException.ThrowIfNullOrWhiteSpace(fileName);

		return dispatcher.RunAsync(() => RunOnUiThreadAsync(project, DeleteAsync, cancellationToken), cancellationToken);

		async Task<ScriptEditOutcome> DeleteAsync(ProjectSessionViewModel session, IStudioScripts scripts)
		{
			// A file that cannot be deleted takes the user nowhere.
			StudioScriptEditReport report = scripts.CheckDelete(fileName);

			if (report.Problem != StudioScriptEditProblem.None)
				return ToOutcome(report, session);

			if (opening.BringToFront(session) is { } hidden)
				return Refuse(hidden.Kind, hidden.Reason);

			using (opening.BeginQuestion())
				report = await scripts.AskToDeleteAsync(fileName, cancellationToken).ConfigureAwait(true);

			if (report.Problem != StudioScriptEditProblem.None)
				return ToOutcome(report, session);

			// Something else can have begun before the answer.
			if (GetBusyReason(session) is { } reason)
				return Refuse(RefusalKind.Busy, reason);

			report = await scripts.DeleteAsync(fileName, extension.Id, cancellationToken).ConfigureAwait(true);

			return report.Problem == StudioScriptEditProblem.Failed
				? Refuse(RefusalKind.Failed, text.Format("TombIDE.Shell.Extensions.Edit.NotDeleted", report.Path ?? string.Empty, report.Detail ?? string.Empty))
				: ToOutcome(report, session);
		}
	}

	/// <inheritdoc/>
	public Task<ScriptReviewOutcome> ReviewAsync(ScriptReview review, CancellationToken cancellationToken = default)
	{
		ArgumentException.ThrowIfNullOrWhiteSpace(review.Title);

		StudioScriptEdit copy = new(review.Title, [.. review.Changes.Select(ToStudioChange)]) { Origin = extension.Id, Description = review.Description };
		IReadOnlyList<ReviewedScript> files = [];

		return dispatcher.RunAsync(RunAsync, cancellationToken);

		async Task<ScriptReviewOutcome> RunAsync()
		{
			ScriptEditOutcome outcome = await RunOnUiThreadAsync(review.Project, AskAsync, cancellationToken).ConfigureAwait(true);

			return new ScriptReviewOutcome(outcome.Kind) { Reason = outcome.Reason, Refusal = outcome.Refusal, RefusedChange = outcome.RefusedChange, Files = files };
		}

		async Task<ScriptEditOutcome> AskAsync(ProjectSessionViewModel session, IStudioScripts scripts)
		{
			// An edit that cannot be made, or that changes nothing, takes the user nowhere.
			StudioScriptEditReport report = await scripts.CheckReviewAsync(copy, cancellationToken).ConfigureAwait(true);

			if (report.Problem != StudioScriptEditProblem.None || !report.IsChanged)
				return ToOutcome(report, session);

			ProjectRefusal? hidden = null;
			ScriptEditOutcome? made = null;
			StudioScriptReview choice = await scripts.AskToReviewAsync(copy, text.Format("TombIDE.Shell.Extensions.ProblemSource", extension.Name), review.OffersToSave, MayShow, MakeAsync, cancellationToken).ConfigureAwait(true);

			if (made is not null)
				return made;

			// The user saw these and took none of them.
			if (choice.Report.Problem == StudioScriptEditProblem.Declined)
				files = Copy(choice, scripts);

			return choice.Report.Problem switch
			{
				StudioScriptEditProblem.Declined => Refuse(RefusalKind.Declined, text["TombIDE.Shell.Extensions.Edit.NotChosen"]),
				StudioScriptEditProblem.NotShown => Refuse(hidden?.Kind ?? RefusalKind.Busy, hidden?.Reason ?? text["TombIDE.Shell.Extensions.WindowOpen"]),
				_ => ToOutcome(choice.Report, session)
			};

			// Another review, or the comparison of the texts, can have taken a while. The user sees the project that the window is about.
			bool MayShow()
			{
				hidden = GetBusyReason(session) is { } reason ? new ProjectRefusal(RefusalKind.Busy, reason) : opening.BringToFront(session);

				return hidden is null;
			}

			// The user has agreed, so neither a late cancel nor another window takes that back, but a project that closes or is worked on does.
			async Task MakeAsync(StudioScriptReview chosen)
			{
				if (opening.GetOperationReason(session) is { } reason)
				{
					made = Refuse(RefusalKind.Busy, reason);
					return;
				}

				// An index would be one of the chosen edit, which the extension does not know.
				ScriptEditOutcome outcome = ToOutcome(await scripts.EditAsync(chosen.Edit!, CancellationToken.None).ConfigureAwait(true), session) with { RefusedChange = null };

				if (outcome.Kind == OutcomeKind.Done)
					files = Copy(chosen, scripts);

				made = outcome;
			}
		}
	}

	// Each file is looked at by itself. A folder that cannot be read says nothing about an edit that is made.
	private static IReadOnlyList<ReviewedScript> Copy(StudioScriptReview review, IStudioScripts scripts)
		=> [.. review.Files.Select(file => new ReviewedScript(file.Path, file.Accepted, file.LeftOut) { IsSaved = scripts.Find(file.Path) is { HasUnsavedChanges: false } })];

	private Task<ScriptEditOutcome> RunAsync(ScriptEdit edit, Func<IStudioScripts, StudioScriptEdit, Task<StudioScriptEditReport>> run, CancellationToken cancellationToken)
	{
		ArgumentException.ThrowIfNullOrWhiteSpace(edit.Title);

		// The extension can change its list while the script editor starts.
		StudioScriptEdit copy = new(edit.Title, [.. edit.Changes.Select(ToStudioChange)]) { Origin = extension.Id, LeavesUnsaved = edit.LeavesUnsaved };

		return dispatcher.RunAsync(
			() => RunOnUiThreadAsync(edit.Project, async (session, scripts) => ToOutcome(await run(scripts, copy).ConfigureAwait(true), session), cancellationToken),
			cancellationToken);
	}

	private async Task<ScriptEditOutcome> RunOnUiThreadAsync(ProjectId project, Func<ProjectSessionViewModel, IStudioScripts, Task<ScriptEditOutcome>> run, CancellationToken cancellationToken)
	{
		if (shell.Find(project) is not { } session)
			return Refuse(RefusalKind.NothingOpen, text["TombIDE.Shell.Extensions.NotOpen"]);

		if (await studios.StartAsync(session, cancellationToken).ConfigureAwait(true) is not { } studio)
			return Refuse(RefusalKind.NothingOpen, text.Format("TombIDE.Shell.Extensions.NoScriptEditor", session.Name));

		return GetBusyReason(session) is { } reason ? Refuse(RefusalKind.Busy, reason) : await run(session, studio.Scripts).ConfigureAwait(true);
	}

	// A window can be about the text that would change, such as the question whether to save it.
	private string? GetBusyReason(ProjectSessionViewModel session)
		=> opening.GetWindowReason() ?? opening.GetOperationReason(session);

	private ScriptEditOutcome ToOutcome(StudioScriptEditReport report, ProjectSessionViewModel session) => report.Problem switch
	{
		StudioScriptEditProblem.None => new ScriptEditOutcome(report.IsChanged ? OutcomeKind.Done : OutcomeKind.Unchanged) { IsRecycled = report.IsRecycled },
		StudioScriptEditProblem.Closed => Refuse(RefusalKind.NothingOpen, text.Format("TombIDE.Shell.Extensions.NoScriptEditor", session.Name)),
		_ => Refuse(ToRefusal(report.Problem), Describe(report)) with { RefusedChange = report.Change }
	};

	private string Describe(StudioScriptEditReport report)
	{
		string key = "TombIDE.Shell.Extensions.Edit." + report.Problem;

		return report.Problem switch
		{
			StudioScriptEditProblem.Failed or StudioScriptEditProblem.Broken => text.Format(key, report.Detail ?? string.Empty),
			_ => text.Format(key, report.Path ?? string.Empty, report.Detail ?? string.Empty)
		};
	}

	private static ScriptEditOutcome Refuse(RefusalKind kind, string reason)
		=> new(OutcomeKind.Refused) { Refusal = kind, Reason = reason };

	private static RefusalKind ToRefusal(StudioScriptEditProblem problem) => problem switch
	{
		StudioScriptEditProblem.Changed => RefusalKind.Changed,
		StudioScriptEditProblem.Unsaved or StudioScriptEditProblem.Unreadable => RefusalKind.Busy,
		StudioScriptEditProblem.Failed or StudioScriptEditProblem.Broken => RefusalKind.Failed,
		StudioScriptEditProblem.Declined => RefusalKind.Declined,
		_ => RefusalKind.NotPossible
	};

	private static StudioScriptChange ToStudioChange(ScriptChange change) => change switch
	{
		ReplaceText replace => new StudioReplaceText(replace.FileName, ScriptCopies.ToStudioRange(replace.Range), replace.Text, replace.ExpectedRevision),
		SetText set => new StudioSetText(set.FileName, set.Text, set.ExpectedRevision),
		CreateScript create => new StudioCreateScript(create.FileName, create.Text),
		RenameScript rename => new StudioRenameScript(rename.FileName, rename.NewFileName),
		_ => throw new ArgumentException($"{change.GetType().Name} is no change of a script file.", nameof(change))
	};
}
