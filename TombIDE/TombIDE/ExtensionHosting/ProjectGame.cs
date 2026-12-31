using Nickelony.Toolkit.AsyncCoordination.Threading;
using Nickelony.Toolkit.Localization;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.Core.EngineUpdate;
using TombIDE.Core.Launching;
using TombIDE.Core.Processes;
using TombIDE.Core.Projects;
using TombIDE.Extensions;
using TombIDE.Presentation.Game;
using TombIDE.Presentation.Shell;
using TombLib.Extensions;
using TombLib.Workbench.Threading;

namespace TombIDE.ExtensionHosting;

/// <summary>
/// Starts and stops the games of the open projects for extensions, and finds their logs.
/// </summary>
/// <param name="shell">Holds the open projects.</param>
/// <param name="opening">Knows what a project is in the middle of.</param>
/// <param name="game">Starts and stops a game.</param>
/// <param name="probe">Finds the programs that run.</param>
/// <param name="logs">Finds the logs.</param>
/// <param name="text">The texts.</param>
/// <param name="dispatcher">The dispatcher of the UI thread, or <see langword="null"/> to work on the thread of the caller.</param>
internal sealed class ProjectGame(ShellViewModel shell, ProjectOpening opening, GameSteps game, IGameProcessProbe probe, IGameLogReader logs, Localizer text, IUiDispatcher? dispatcher = null) : IProjectGame
{
	/// <inheritdoc/>
	public async Task<bool> IsRunningAsync(ProjectId project, CancellationToken cancellationToken = default)
	{
		cancellationToken.ThrowIfCancellationRequested();

		return FindProject(project) is { } open && await IsRunningAsync(open, cancellationToken).ConfigureAwait(true);
	}

	/// <inheritdoc/>
	public Task<ProjectOutcome> StartAsync(ProjectId project, CancellationToken cancellationToken = default)
		=> dispatcher.RunAsync(() => StartOnUiThreadAsync(project, cancellationToken), cancellationToken);

	/// <inheritdoc/>
	public Task<ProjectOutcome> StopAsync(ProjectId project, CancellationToken cancellationToken = default)
		=> dispatcher.RunAsync(() => StopOnUiThreadAsync(project, cancellationToken), cancellationToken);

	/// <inheritdoc/>
	public async Task<IReadOnlyList<string>?> GetLogFilesAsync(ProjectId project, CancellationToken cancellationToken = default)
	{
		cancellationToken.ThrowIfCancellationRequested();

		if (FindProject(project) is not { } open)
			return null;

		return [.. (await logs.ListAsync(open, cancellationToken).ConfigureAwait(true)).Select(static file => file.Path)];
	}

	private async Task<ProjectOutcome> StartOnUiThreadAsync(ProjectId id, CancellationToken cancellationToken)
	{
		if (shell.Find(id) is not { } session)
			return RefuseClosed();

		// The start makes the files that the game needs.
		await session.WhenStartedAsync(cancellationToken).ConfigureAwait(true);

		cancellationToken.ThrowIfCancellationRequested();

		if (!shell.Sessions.Contains(session))
			return RefuseClosed();

		if (opening.GetWorkReason(session) is { } busy)
			return ProjectOpening.Refuse(RefusalKind.Busy, busy, session);

		try
		{
			GameLaunchDecision decision = await game.StartAsync(session, cancellationToken).ConfigureAwait(true);

			return decision.Status switch
			{
				GameLaunchStatus.Ready => Answer(session, OutcomeKind.Done),
				GameLaunchStatus.AlreadyRunning => Answer(session, OutcomeKind.Unchanged),
				GameLaunchStatus.NeedsCompiledScript => ProjectOpening.Refuse(RefusalKind.NotPossible, text["TombIDE.Shell.Launch.NeedsCompiledScript"], session),
				_ => ProjectOpening.Refuse(RefusalKind.NotPossible, text.Format("TombIDE.Shell.Launch.NoLauncher", session.Name), session)
			};
		}
		catch (ProcessStartException exception)
		{
			return ProjectOpening.Refuse(RefusalKind.Failed, text.Format("TombIDE.Shell.Launch.Failed", session.Name, exception.Message), session);
		}
	}

	private async Task<ProjectOutcome> StopOnUiThreadAsync(ProjectId id, CancellationToken cancellationToken)
	{
		if (shell.Find(id) is not { } session)
			return RefuseClosed();

		GameStopResult result = await game.StopStartedAsync(session, cancellationToken).ConfigureAwait(true);

		if (result.Failed.Count > 0)
			return ProjectOpening.Refuse(RefusalKind.Failed, text.Format("TombIDE.Shell.Extensions.StopFailed", string.Join(", ", result.Failed)), session) with { StoppedPrograms = result.Stopped };

		if (result.Stopped.Count > 0)
			return Answer(session, OutcomeKind.Done) with { StoppedPrograms = result.Stopped };

		return await IsRunningAsync(session.Session.Project, cancellationToken).ConfigureAwait(true)
			? ProjectOpening.Refuse(RefusalKind.NotPossible, text.Format("TombIDE.Shell.Extensions.NotStartedHere", session.Name), session)
			: Answer(session, OutcomeKind.Unchanged);
	}

	private Project? FindProject(ProjectId id)
	{
		Project? project = null;

		dispatcher.RunOnUiThread(() => project = shell.Find(id)?.Session.Project);

		return project;
	}

	// Looking at every program of Windows takes a moment.
	private Task<bool> IsRunningAsync(Project project, CancellationToken cancellationToken)
		=> Task.Run(() => probe.FindRunning(project.Root).Count > 0, cancellationToken);

	private ProjectOutcome RefuseClosed()
		=> ProjectOpening.Refuse(RefusalKind.NothingOpen, text["TombIDE.Shell.Extensions.NotOpen"]);

	private static ProjectOutcome Answer(ProjectSessionViewModel session, OutcomeKind kind)
		=> new(kind) { Project = ProjectCopies.Copy(session.Session) };
}
