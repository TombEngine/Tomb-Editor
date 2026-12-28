using Nickelony.Toolkit.Localization;
using NLog;
using System;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.Core.Launching;
using TombIDE.Core.Processes;
using TombIDE.Presentation.Shell;

namespace TombIDE.Presentation.Game;

/// <summary>
/// Starts and stops the game of an open project without a message box: the caller gets the outcome, and the status bar tells of a game that started.
/// </summary>
/// <param name="launcher">Starts the game.</param>
/// <param name="stopper">Stops the game.</param>
/// <param name="status">Tells the user what was done.</param>
/// <param name="text">The texts.</param>
public sealed class GameSteps(IGameLauncher launcher, IGameStopper stopper, IShellStatus status, Localizer text)
{
	private static readonly TimeSpan s_stopWait = TimeSpan.FromSeconds(10);
	private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

	/// <summary>
	/// Starts the game of a project when nothing keeps it from starting, after what a page kept back for a moment was written: the game reads the files of the project.
	/// </summary>
	/// <param name="session">The project.</param>
	/// <param name="cancellationToken">Keeps the game from starting, also while the pages write.</param>
	/// <returns>The decision of the launcher; the game was started when its status is <see cref="GameLaunchStatus.Ready"/>.</returns>
	/// <exception cref="ProcessStartException">Windows could not start the program; the reason is logged.</exception>
	public async Task<GameLaunchDecision> StartAsync(ProjectSessionViewModel session, CancellationToken cancellationToken = default)
	{
		await session.FlushPendingWorkAsync().ConfigureAwait(true);
		cancellationToken.ThrowIfCancellationRequested();

		GameLaunchDecision decision;

		try
		{
			decision = launcher.Launch(session.Session.Project);
		}
		catch (ProcessStartException exception)
		{
			s_logger.Warn(exception, "The game of {0} could not be started.", session.Name);

			throw;
		}

		if (decision.Status == GameLaunchStatus.Ready)
		{
			status.Report(text.Format("TombIDE.Shell.Launch.Started", session.Name));
			s_logger.Info("Started the game of {0}.", session.Name);
		}

		return decision;
	}

	/// <summary>
	/// Stops every program that runs from the engine folder of a project, and its launcher, and waits up to 10 seconds for each to end.
	/// </summary>
	/// <param name="session">The project.</param>
	/// <param name="cancellationToken">A token that cancels the waits.</param>
	/// <returns>The programs that were stopped and the ones that could not be.</returns>
	public Task<GameStopResult> StopAsync(ProjectSessionViewModel session, CancellationToken cancellationToken = default)
		=> LogStopAsync(session, stopper.StopAsync(session.Session.Project, s_stopWait, cancellationToken));

	/// <summary>
	/// Stops the programs that TombIDE started as the game of a project, and what they started, and waits up to 10 seconds for each to end. A program that the user started another way goes on.
	/// </summary>
	/// <param name="session">The project.</param>
	/// <param name="cancellationToken">A token that cancels the waits.</param>
	/// <returns>The programs that were stopped and the ones that could not be.</returns>
	public Task<GameStopResult> StopStartedAsync(ProjectSessionViewModel session, CancellationToken cancellationToken = default)
		=> LogStopAsync(session, stopper.StopStartedAsync(session.Session.Project, s_stopWait, cancellationToken));

	private static async Task<GameStopResult> LogStopAsync(ProjectSessionViewModel session, Task<GameStopResult> stop)
	{
		GameStopResult result = await stop.ConfigureAwait(true);

		if (result.Stopped.Count > 0)
			s_logger.Info("Stopped the game of {0}: {1}.", session.Name, string.Join(", ", result.Stopped));

		return result;
	}
}
