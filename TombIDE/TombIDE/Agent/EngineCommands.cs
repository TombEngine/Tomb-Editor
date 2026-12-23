using Nickelony.Toolkit.Commands;
using Nickelony.Toolkit.Localization;
using NLog;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.Core.EngineUpdate;
using TombIDE.Core.Projects;
using TombIDE.Core.Utilities;
using TombIDE.Presentation.EngineUpdate;
using TombIDE.Presentation.Shell;
using TombIDE.ScriptingStudio.Agent;
using TombLib.Workbench.Commands;

namespace TombIDE.Agent;

/// <summary>
/// The commands of an agent for the engine folder of a project: read where the engine stands against the latest package, update it or apply the same version again, and remove the logs and
/// error dumps of the game.
/// </summary>
/// <remarks>
/// <para>
/// The state and the update are those of the Update Engine page (<see cref="SessionEngineStatus"/>), so the status bar and the notice of the Level Manager follow what a command read or changed. While an
/// update of an agent runs the project is busy, as it is on the page: it is not closed, and no level is built.
/// </para>
/// <para>
/// An update replaces files and has no undo step; it copies the files into a backup folder first and puts them back when it fails.
/// </para>
/// </remarks>
internal sealed class EngineCommands(ShellViewModel shell, EngineStatusTracker engines, ILogCleaner logs, IShellStatus status, Localizer text) : ICommandContributor
{
	private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

	/// <inheritdoc/>
	public string Contributor => "agent.engine";

	/// <inheritdoc/>
	public IEnumerable<CommandDescriptor> CreateCommands(ICommandStateNotifier state)
	{
		yield return CommandDescriptor
			.Create<ProjectArguments, EngineStatusResult>(AgentCommandIds.GetEngineStatus, CommandKind.Query, GetStatusAsync)
			.WithTitle("Get Engine Status")
			.WithCategory("Engine")
			.WithDescription("Compares the installed engine of a project with the latest package that this TombIDE has, as the Update Engine page does: the state, the two versions, what an update replaces, and what keeps it from starting (a game that runs, a file that is open). Read it before project.updateEngine and tell the user what is replaced.");

		yield return CommandDescriptor
			.Create<UpdateEngineArguments, EngineUpdateAnswer>(AgentCommandIds.UpdateProjectEngine, CommandKind.Action, UpdateAsync)
			.WithTitle("Update Engine")
			.WithCategory("Engine")
			.WithDescription("Updates the engine of a project to the latest package, as the Update Engine page does, or applies the same version again (reapply). The files that it replaces (replacedPaths of project.getEngineStatus) are copied into a backup folder of the project first, and are put back when replacing them fails; levels, scripts and everything else are kept. The game must not run and no level may be built. It can be canceled until the files are replaced. Build every level again afterwards (levels.build without a level). It can take a minute; it reports its progress.");

		yield return CommandDescriptor
			.Create<ProjectArguments, DeleteLogsResult>(AgentCommandIds.DeleteGameLogs, CommandKind.Action, DeleteLogsAsync)
			.WithTitle("Delete Game Logs")
			.WithCategory("Game")
			.WithDescription("Moves the logs and error dumps in the engine folder of a project into the recycle bin, as Delete Logs and Error Dumps of the Level Manager does: the files that game.readLog lists, and the folders of dumps of the engine. A file that a program has open is left and counted. A project without logs answers that nothing was found.");
	}

	private async Task<EngineStatusResult> GetStatusAsync(ProjectArguments arguments, CommandContext context, CancellationToken cancellationToken)
	{
		ProjectSessionViewModel session = await AgentProjects.FindStartedAsync(shell, arguments.Project, cancellationToken).ConfigureAwait(true);

		return Describe(session, await ReadAsync(session, cancellationToken).ConfigureAwait(true));
	}

	private async Task<EngineUpdateAnswer> UpdateAsync(UpdateEngineArguments arguments, CommandContext context, CancellationToken cancellationToken)
	{
		ProjectSessionViewModel session = await AgentProjects.FindStartedAsync(shell, arguments.Project, cancellationToken).ConfigureAwait(true);

		AgentProjects.RequireIdle(session);

		// From here to the end of the update the project is busy: another command, a build or a close that comes meanwhile is refused.
		using IDisposable operation = session.BeginOperation(text["TombIDE.Shell.EngineUpdate.Title"]);

		SessionEngineStatus engine = await ReadAsync(session, cancellationToken).ConfigureAwait(true);
		EngineUpdateStatus before = RequireUpdatable(session, engine, arguments.Reapply);
		string name = before.Engine.DisplayName;
		EngineUpdateResult result;

		status.Report(text.Format("TombIDE.Shell.EngineUpdate.Status.Updating", name));

		try
		{
			var progress = new Progress<EngineUpdateProgress>(step => context.Report(step.Fraction, step.Step.ToString()));

			result = await engine.UpdateAsync(before, progress, cancellationToken).ConfigureAwait(true);
		}
		catch (OperationCanceledException)
		{
			status.Report(text["TombIDE.Shell.EngineUpdate.Status.Canceled"]);

			throw;
		}
		catch (Exception exception) when (exception is EngineUpdateException or IOException or UnauthorizedAccessException or InvalidOperationException)
		{
			s_logger.Warn(exception, "An agent could not update the engine of {0}.", session.Name);

			status.ReportFailure(text.Format("TombIDE.Shell.EngineUpdate.Status.Failed", name));

			throw new CommandUnavailableException(DescribeFailure(exception), exception);
		}

		s_logger.Info("An agent updated the engine of {0} from {1} to {2}; the previous files are in {3}.", session.Name, result.From, result.To, result.BackupFolder);

		status.Report(text.Format("TombIDE.Shell.EngineUpdate.Status.Updated", name, result.To));

		// The page reads the state only when it is opened or asked to: one that is in front would go on offering the update that was just made.
		if (session.CurrentPage is UpdateEnginePageViewModel page)
			await page.CheckAgainCommand.ExecuteAsync(null).ConfigureAwait(true);

		// The engine is replaced: a cancellation that comes now does not hide the new version and the backup.
		return new EngineUpdateAnswer(
			result.From.ToString(),
			result.To.ToString(),
			before.State == EngineUpdateState.UpToDate,
			result.BackupFolder,
			result.ReplacedPaths,
			result.Warnings,
			Describe(session, await ReadAsync(session, CancellationToken.None).ConfigureAwait(true)));
	}

	private async Task<DeleteLogsResult> DeleteLogsAsync(ProjectArguments arguments, CommandContext context, CancellationToken cancellationToken)
	{
		ProjectSessionViewModel session = await AgentProjects.FindStartedAsync(shell, arguments.Project, cancellationToken).ConfigureAwait(true);

		// A build writes into the engine folder, so the command of the Level Manager waits for it too.
		AgentProjects.RequireIdle(session);

		Project project = session.Session.Project;

		try
		{
			LogItems items = await logs.FindAsync(project, cancellationToken).ConfigureAwait(true);
			LogCleaningResult result = items.Count == 0 ? new LogCleaningResult(0, 0) : await logs.DeleteAsync(items, cancellationToken).ConfigureAwait(true);
			LogItems left = result.Failed == 0 ? new LogItems([], []) : await logs.FindAsync(project, cancellationToken).ConfigureAwait(true);

			s_logger.Info("An agent moved {0} logs of {1} into the recycle bin and left {2}.", result.Removed, session.Name, result.Failed);

			return new DeleteLogsResult(project.EngineRoot, List(project, items), result.Removed, result.Failed, List(project, left));
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			throw new CommandUnavailableException($"The logs of '{session.Name}' could not be listed: {exception.Message}", exception);
		}
	}

	private static string[] List(Project project, LogItems items)
		=> [.. items.Files.Concat(items.Folders).Select(path => AgentProjects.Relative(project.EngineRoot, path))];

	private async Task<SessionEngineStatus> ReadAsync(ProjectSessionViewModel session, CancellationToken cancellationToken)
	{
		SessionEngineStatus engine = engines.For(session);

		await engine.RefreshAsync().WaitAsync(cancellationToken).ConfigureAwait(true);

		return engine;
	}

	private static EngineStatusResult Describe(ProjectSessionViewModel session, SessionEngineStatus engine)
	{
		if (engine.Status is not { } status)
			throw Unreadable(session);

		bool isBuilding = AgentProjects.IsBuilding(session);
		bool canStart = engine.Blockers.Count == 0 && !isBuilding;

		return new EngineStatusResult(
			session.ProjectFile,
			status.Engine.Id,
			status.Engine.DisplayName,
			status.State,
			engine.Installed?.ToString(),
			status.Latest?.ToString(),
			status.State == EngineUpdateState.Available && canStart,
			status.State == EngineUpdateState.UpToDate && canStart,
			status.BlockReason?.ToString(),
			status.Package?.SourceName,
			status.ReplacedPaths,
			[.. engine.Blockers.Select(static blocker => new EngineBlockerEntry(blocker.Kind, blocker.Detail))],
			isBuilding);
	}

	private static EngineUpdateStatus RequireUpdatable(ProjectSessionViewModel session, SessionEngineStatus engine, bool reapply)
	{
		if (engine.Status is not { } status)
			throw Unreadable(session);

		string name = status.Engine.DisplayName;

		if (status.State == EngineUpdateState.UpToDate && !reapply)
			throw new CommandUnavailableException($"{name} {status.Installed} is up to date. To apply the same version again, set reapply to true.");

		if (status.State == EngineUpdateState.Available && reapply)
			throw new CommandInvalidArgumentsException($"{name} {status.Installed} is not up to date: {status.Latest} is available. Set reapply to false to update to it.");

		if (!status.CanApply)
			throw new CommandUnavailableException($"The engine of '{session.Name}' ({name} {status.Installed}) cannot be updated ({status.State}{(status.BlockReason is { } reason ? ": " + reason : string.Empty)}). project.getEngineStatus tells what the state means.");

		return engine.Blockers.Count == 0
			? status
			: throw new CommandUnavailableException("The update cannot start. " + DescribeBlockers(engine.Blockers));
	}

	private static CommandUnavailableException Unreadable(ProjectSessionViewModel session)
		=> new($"The state of the engine of '{session.Name}' could not be read. The log of TombIDE has the reason.");

	private static string DescribeBlockers(IEnumerable<UpdateBlocker> blockers)
		=> string.Join(" ", blockers.Select(static blocker => blocker.Kind switch
		{
			UpdateBlockerKind.EngineFolderMissing => "The project has no Engine folder (the legacy project structure), which TombIDE does not update.",
			UpdateBlockerKind.GameRunning => $"The game or another program of the project runs ({blocker.Detail}); stop it first with game.stop.",
			UpdateBlockerKind.FileLocked => $"Another program has the file {blocker.Detail} open.",
			_ => $"The file {blocker.Detail} cannot be written."
		}));

	private static string DescribeFailure(Exception exception)
	{
		if (exception is not EngineUpdateException failure)
			return "The engine was not updated: " + exception.Message;

		string outcome = failure switch
		{
			{ Problem: EngineUpdateProblem.Blocked } => "Nothing was changed. " + DescribeBlockers(failure.Blockers),
			{ Problem: EngineUpdateProblem.ReplacingFailed or EngineUpdateProblem.ReplacingBlocked, IsRestored: true } => "The previous files were put back.",
			{ Problem: EngineUpdateProblem.ReplacingFailed or EngineUpdateProblem.ReplacingBlocked } => $"The previous files could not all be put back; they are in {failure.BackupFolder}. Tell the user.",
			_ => "Nothing was changed."
		};

		string blocked = failure.BlockedFolder is { } folder ? $" Another program, usually an antivirus, blocked a file; the user can allow the folder {folder} in it." : string.Empty;

		return $"The engine was not updated ({failure.Problem}): {failure.InnerException?.Message ?? failure.Message} {outcome}{blocked}";
	}
}
