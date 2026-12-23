using Nickelony.CodeKit.Text.Diagnostics;
using Nickelony.Toolkit.Commands;
using Nickelony.Toolkit.Localization;
using NLog;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.Core;
using TombIDE.Core.Build;
using TombIDE.Core.EngineUpdate;
using TombIDE.Core.Launching;
using TombIDE.Core.Processes;
using TombIDE.Core.Projects;
using TombIDE.Presentation.LevelManager;
using TombIDE.Presentation.Shell;
using TombIDE.Presentation.Shell.Pages;
using TombIDE.ScriptingStudio.Agent;
using TombIDE.ScriptingStudio.Hosting;
using TombIDE.Studio;
using TombLib.Scripting.Building;
using TombLib.Workbench.Commands;

namespace TombIDE.Agent;

/// <summary>
/// The commands of an agent that build and play a project: build one level or every level with Tomb Editor, start the game, stop it, and read the logs that it writes.
/// </summary>
/// <remarks>
/// <para>
/// A build runs in the Output pane of the Level Manager, queued with the builds of the user, so the user sees it and can cancel it; the command answers when it ended, with what happened to each
/// level. The script is built by the Scripting Studio of the project, as its Build command does, which an engine that reads a compiled script needs before the game starts.
/// </para>
/// <para>
/// The game is started as Launch Game starts it, after the work that a page kept back is written. Its launcher may end as soon as the engine runs, so stopping the game stops every program that runs
/// from the engine folder of the project. The logs are the ones that Delete Logs would remove (the log layout of the engine), the one written last first.
/// </para>
/// </remarks>
internal sealed class PlayCommands(
	ShellViewModel shell,
	IGameLauncher launcher,
	IGameStopper stopper,
	IGameLogReader logs,
	IGameProcessProbe probe,
	IShellStatus status,
	Localizer text,
	TimeProvider time) : ICommandContributor
{
	private const int MaxLogLines = 2000;
	private const int MaxScriptProblems = 200;

	private static readonly TimeSpan s_stopWait = TimeSpan.FromSeconds(10);
	private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

	// When game.start last started the game of each session, so a log can be told to be of that run.
	private readonly ConcurrentDictionary<Guid, DateTime> _starts = new();

	/// <inheritdoc/>
	public string Contributor => "agent.play";

	/// <inheritdoc/>
	public IEnumerable<CommandDescriptor> CreateCommands(ICommandStateNotifier state)
	{
		yield return CommandDescriptor
			.Create<BuildLevelsArguments, BuildLevelsResult>(AgentCommandIds.BuildLevels, CommandKind.Action, BuildAsync)
			.WithTitle("Build Levels")
			.WithCategory("Build")
			.WithDescription("Builds one level, or every level of a project, with Tomb Editor in its batch mode, as Re-build Level and Re-build All Levels do: the .prj2 file that each level opens is compiled into the level file that the game reads. The saved file is built, so changes that are unsaved in Tomb Editor are not in it: run level.save of the tombeditor server first. The build is queued behind a build that runs and shows in the Output pane of the Level Manager, where the user can cancel it. The answer comes when it ended: the outcome, and for each level its status, the compiled file, the reason of a failure and the warnings. A level takes from seconds to minutes.");

		yield return CommandDescriptor
			.Create<ProjectArguments, ScriptBuildResult>(AgentCommandIds.BuildProjectScript, CommandKind.Action, BuildScriptAsync)
			.WithTitle("Build Script")
			.WithCategory("Build")
			.WithDescription($"Builds the script of a project with its Scripting Studio, as the Build command of the studio does: every modified script file is saved first, then the compiler of the engine runs, and the output and the problems show in the studio. The answer comes when it ended: the outcome and the problems, at most {MaxScriptProblems}. An engine without a script build (one whose scripts the game reads as they are) is refused. It takes from seconds to a minute.");

		yield return CommandDescriptor
			.Create<ProjectArguments, GameStartResult>(AgentCommandIds.StartGame, CommandKind.Action, StartAsync)
			.WithTitle("Start Game")
			.WithCategory("Game")
			.WithDescription("Starts the game of a project, as Launch Game does: the launcher of the project (or the engine executable), with the debug argument of the engine when it has one. A game that runs already is not started again (status AlreadyRunning). An engine that reads a compiled script needs one first: build the script with project.buildScript. The game plays the levels as they were built last: after a change, run level.save of the tombeditor server, then levels.build, before it starts. Read what the game writes with game.readLog and stop it with game.stop.");

		yield return CommandDescriptor
			.Create<ProjectArguments, GameStopEntry>(AgentCommandIds.StopGame, CommandKind.Action, StopAsync)
			.WithTitle("Stop Game")
			.WithCategory("Game")
			.WithDescription("Stops the game of a project: every program that runs from the engine folder of the project, and its launcher, with the programs that they started (a tool of the engine folder that the user opened is stopped too). It waits up to 10 seconds for each to end. A game that is stopped saves nothing. Another program of the project folder, outside of the engine folder, is not stopped; game.start counts it as running and names it in runningPrograms.");

		yield return CommandDescriptor
			.Create<ReadGameLogArguments, GameLogResult>(AgentCommandIds.ReadGameLog, CommandKind.Query, ReadLogAsync)
			.WithTitle("Read Game Log")
			.WithCategory("Game")
			.WithDescription("Lists the logs and error dumps that the game wrote into the engine folder of a project (the files that Delete Logs removes) and reads the end of one: the log written last, or the one that file names. It tells whether each log was written since game.start started the game, and whether the game runs. A log is read while the game writes it.");
	}

	private async Task<BuildLevelsResult> BuildAsync(BuildLevelsArguments arguments, CommandContext context, CancellationToken cancellationToken)
	{
		ProjectSessionViewModel session = await AgentProjects.FindStartedAsync(shell, arguments.Project, cancellationToken).ConfigureAwait(true);

		AgentProjects.RequireIdle(session, allowWhileBuilding: true);

		// The build runs in the Output pane of the Level Manager, which the session makes when it is first asked for.
		if (session.GetPage(ShellPageIds.Levels) is not LevelManagerPageViewModel page)
			throw new CommandUnavailableException($"The project '{session.Name}' has no Level Manager to build in.");

		await page.Loaded.ConfigureAwait(true);

		Task<BuildResult> build;

		if (string.IsNullOrWhiteSpace(arguments.Level))
		{
			build = page.Build.BuildAllAsync();
		}
		else
		{
			ProjectLevel level = LevelCommands.FindLevel(session.Session.Project, arguments.Level);
			LevelRowViewModel? row = FindRow(page, level);

			// A level that the list has not read yet (made outside of TombIDE a moment ago) is read once more before the build is refused.
			if (row is null)
			{
				await page.List.ReloadAsync(select: level.Directory).ConfigureAwait(true);

				row = FindRow(page, level)
					?? throw new CommandUnavailableException($"The Level Manager does not list '{level.Name}' yet. Try again in a moment.");
			}

			if (row.IsBuilding)
				throw new CommandUnavailableException($"The level '{level.Name}' is being built or waits to be built already. Ask again when that build ended.");

			build = page.Build.BuildLevelAsync(row);
		}

		context.Report(null, "Building");

		// A call that is canceled stops waiting; the build goes on in the Output pane, where the user can cancel it.
		BuildResult result = await build.WaitAsync(cancellationToken).ConfigureAwait(true);

		s_logger.Info("An agent built the levels of {0}: {1}.", session.Name, result.Outcome);

		return Describe(session.Session.Project, result);
	}

	private async Task<ScriptBuildResult> BuildScriptAsync(ProjectArguments arguments, CommandContext context, CancellationToken cancellationToken)
	{
		ProjectSessionViewModel session = await AgentProjects.FindStartedAsync(shell, arguments.Project, cancellationToken).ConfigureAwait(true);

		// A build of the levels writes other files than the script, so the two can run together, as they can for the user.
		AgentProjects.RequireIdle(session, allowWhileBuilding: true);

		if (session.Studio is not ScriptingSessionStudio studio)
			throw new CommandUnavailableException($"The project '{session.Name}' has no Scripting Studio, which builds the script.");

		context.Report(null, "Building the script");

		ScriptBuildReport report = await studio.BuildScriptAsync(cancellationToken).ConfigureAwait(true);

		s_logger.Info("An agent built the script of {0}: {1}.", session.Name, report.Outcome);

		return report.Outcome switch
		{
			ScriptBuildOutcome.Succeeded or ScriptBuildOutcome.Failed => Describe(session.Session.Project, report),
			ScriptBuildOutcome.NoBuilder => throw new CommandUnavailableException($"The engine of '{session.Name}' has no script build: the game reads the script files as they are."),
			_ => throw new CommandUnavailableException("The build of the script did not run to its end: another build took over, or the project closed. Try again.")
		};
	}

	private static ScriptBuildResult Describe(Project project, ScriptBuildReport report)
	{
		ScriptProblem[] ordered = [.. report.Problems.OrderBy(static problem => RankOf(problem.Severity))];

		ScriptBuildProblemEntry[] entries =
		[
			.. ordered.Take(MaxScriptProblems).Select(static problem => new ScriptBuildProblemEntry(
				problem.Severity.ToString(),
				problem.Message,
				problem.FilePath,
				problem.Range?.Start.Line,
				problem.Range?.Start.Character,
				problem.Code))
		];

		return new ScriptBuildResult(
			project.FilePath,
			report.Outcome.ToString(),
			Math.Round(report.Duration.TotalSeconds, 1),
			ordered.Count(static problem => problem.Severity == DiagnosticSeverity.Error),
			ordered.Count(static problem => problem.Severity == DiagnosticSeverity.Warning),
			entries,
			ordered.Length > entries.Length);
	}

	// The values of the severity are no ranking: the order is spelled out, the worst first.
	private static int RankOf(DiagnosticSeverity severity) => severity switch
	{
		DiagnosticSeverity.Error => 0,
		DiagnosticSeverity.Warning => 1,
		DiagnosticSeverity.Information => 2,
		DiagnosticSeverity.Hint => 3,
		_ => 4
	};

	private static LevelRowViewModel? FindRow(LevelManagerPageViewModel page, ProjectLevel level)
		=> page.List.AllRows.FirstOrDefault(candidate => FolderPaths.IsSame(candidate.Level.Directory, level.Directory));

	private static BuildLevelsResult Describe(Project project, BuildResult result)
	{
		IReadOnlyList<ProjectLevel> levels = project.ListLevels();

		LevelBuildEntry[] entries =
		[
			.. result.Levels.Select(level => new LevelBuildEntry(
				levels.FirstOrDefault(candidate => FolderPaths.IsSame(candidate.Directory, Path.GetDirectoryName(level.Prj2Path) ?? string.Empty))?.Name,
				level.Prj2Path,
				level.Status.ToString(),
				level.Reason,
				level.OutputPath,
				level.Message,
				level.Warnings))
		];

		return new BuildLevelsResult(result.Outcome.ToString(), result.ExitCode, result.Message, result.Built.Count(), result.Failed.Count(), entries);
	}

	private async Task<GameStartResult> StartAsync(ProjectArguments arguments, CommandContext context, CancellationToken cancellationToken)
	{
		ProjectSessionViewModel session = await AgentProjects.FindStartedAsync(shell, arguments.Project, cancellationToken).ConfigureAwait(true);

		// The game reads the levels that a build writes, and the files that a page writes.
		AgentProjects.RequireIdle(session);

		// The game reads the files of the project: what a page kept back for a moment is written first.
		await session.FlushPendingWorkAsync().ConfigureAwait(true);

		Project project = session.Session.Project;
		GameLaunchDecision decision;

		try
		{
			decision = launcher.Launch(project);
		}
		catch (ProcessStartException exception)
		{
			s_logger.Warn(exception, "An agent could not start the game of {0}.", session.Name);

			throw new CommandUnavailableException($"The game could not be started: {exception.Message}", exception);
		}

		switch (decision.Status)
		{
			case GameLaunchStatus.Ready:
			{
				DateTime started = time.GetUtcNow().UtcDateTime;

				_starts[session.Session.Id] = started;

				status.Report(text.Format("TombIDE.Shell.Launch.Started", session.Name));
				s_logger.Info("An agent started the game of {0}.", session.Name);

				return new GameStartResult(Started: true, decision.Status.ToString(), decision.LauncherPath, decision.Arguments, [], started);
			}

			case GameLaunchStatus.AlreadyRunning:
				return new GameStartResult(Started: false, decision.Status.ToString(), decision.LauncherPath, decision.Arguments, decision.RunningPrograms, StartedUtc: null);

			case GameLaunchStatus.NeedsCompiledScript:
				throw new CommandUnavailableException($"The engine reads a compiled script ({decision.MissingFile}) and there is none yet. Build the script first with project.buildScript.");

			default:
				throw new CommandUnavailableException($"The project '{session.Name}' has no program that starts the game (no launcher and no engine executable).");
		}
	}

	private async Task<GameStopEntry> StopAsync(ProjectArguments arguments, CommandContext context, CancellationToken cancellationToken)
	{
		ProjectSessionViewModel session = AgentProjects.Find(shell, arguments.Project);
		GameStopResult result = await stopper.StopAsync(session.Session.Project, s_stopWait, cancellationToken).ConfigureAwait(true);

		if (result.Stopped.Count > 0)
			s_logger.Info("An agent stopped the game of {0}: {1}.", session.Name, string.Join(", ", result.Stopped));

		return new GameStopEntry(result.Stopped, result.Failed);
	}

	private async Task<GameLogResult> ReadLogAsync(ReadGameLogArguments arguments, CommandContext context, CancellationToken cancellationToken)
	{
		if (arguments.MaxLines is < 1 or > MaxLogLines)
			throw new CommandInvalidArgumentsException($"maxLines must be from 1 to {MaxLogLines}.");

		ProjectSessionViewModel session = AgentProjects.Find(shell, arguments.Project);
		Project project = session.Session.Project;
		string engineRoot = project.EngineRoot;
		DateTime? started = _starts.TryGetValue(session.Session.Id, out DateTime value) ? value : null;
		IReadOnlyList<GameLogFile> files = await logs.ListAsync(project, cancellationToken).ConfigureAwait(true);
		bool running = await Task.Run(() => probe.FindRunning(project.Root).Count > 0, cancellationToken).ConfigureAwait(true);

		GameLogEntry[] entries = [.. files.Select(file => new GameLogEntry(AgentProjects.Relative(engineRoot, file.Path), file.Length, file.LastWriteUtc, started is { } since ? file.LastWriteUtc >= since : null))];
		GameLogFile? chosen = FindLog(files, engineRoot, arguments.File);

		if (chosen is null)
			return new GameLogResult(engineRoot, running, started, entries, null, [], IsTruncated: false);

		GameLogText read;

		try
		{
			read = await logs.ReadAsync(chosen, arguments.MaxLines, cancellationToken).ConfigureAwait(true);
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			throw new CommandUnavailableException($"The log '{chosen.Path}' cannot be read: {exception.Message}", exception);
		}

		return new GameLogResult(engineRoot, running, started, entries, AgentProjects.Relative(engineRoot, chosen.Path), read.Lines, read.IsTruncated);
	}

	private static GameLogFile? FindLog(IReadOnlyList<GameLogFile> files, string engineRoot, string? wanted)
	{
		if (string.IsNullOrWhiteSpace(wanted))
			return files.Count > 0 ? files[0] : null;

		string name = wanted.Trim();

		return files.FirstOrDefault(file => string.Equals(AgentProjects.Relative(engineRoot, file.Path), name, StringComparison.OrdinalIgnoreCase))
			?? files.FirstOrDefault(file => string.Equals(Path.GetFileName(file.Path), name, StringComparison.OrdinalIgnoreCase))
			?? throw new CommandInvalidArgumentsException($"The engine folder has no log '{name}'. Call game.readLog without file to list the logs.");
	}
}
