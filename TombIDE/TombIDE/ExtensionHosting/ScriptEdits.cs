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
	{
		ArgumentException.ThrowIfNullOrWhiteSpace(edit.Title);

		// The extension can change its list while the script editor starts.
		StudioScriptEdit copy = new(edit.Title, [.. edit.Changes.Select(ToStudioChange)]) { Origin = extension.Id };

		return dispatcher.RunAsync(() => ApplyOnUiThreadAsync(edit.Project, copy, cancellationToken), cancellationToken);
	}

	private async Task<ScriptEditOutcome> ApplyOnUiThreadAsync(ProjectId project, StudioScriptEdit edit, CancellationToken cancellationToken)
	{
		if (shell.Find(project) is not { } session)
			return Refuse(RefusalKind.NothingOpen, text["TombIDE.Shell.Extensions.NotOpen"]);

		if (await studios.StartAsync(session, cancellationToken).ConfigureAwait(true) is not { } studio)
			return Refuse(RefusalKind.NothingOpen, text.Format("TombIDE.Shell.Extensions.NoScriptEditor", session.Name));

		// A window can be about the text that the edit would change, such as the question whether to save it.
		if ((opening.GetWindowReason() ?? opening.GetOperationReason(session)) is { } reason)
			return Refuse(RefusalKind.Busy, reason);

		StudioScriptEditReport report = await studio.Scripts.EditAsync(edit, cancellationToken).ConfigureAwait(true);

		if (report.Problem == StudioScriptEditProblem.None)
			return new ScriptEditOutcome(report.IsChanged ? OutcomeKind.Done : OutcomeKind.Unchanged);

		if (report.Problem == StudioScriptEditProblem.Closed)
			return Refuse(RefusalKind.NothingOpen, text.Format("TombIDE.Shell.Extensions.NoScriptEditor", session.Name));

		return Refuse(ToRefusal(report.Problem), Describe(report)) with { RefusedChange = report.Change };
	}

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
