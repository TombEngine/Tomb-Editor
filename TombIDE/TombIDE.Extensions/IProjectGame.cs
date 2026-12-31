using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using TombLib.Extensions;

namespace TombIDE.Extensions;

/// <summary>
/// Starts and stops the game of an open project and finds the logs that it writes, for something like a test that runs the game again and again or a view of the last crash. It can be used on any
/// thread.
/// Only TombIDE implements it, and a later version can add members.
/// </summary>
/// <remarks>The game plays the levels and the scripts as they were built last.</remarks>
public interface IProjectGame
{
	/// <summary>
	/// Tells whether the game of a project runs, whoever started it. Another program from the folder of the project counts too.
	/// </summary>
	/// <param name="project">The project.</param>
	/// <param name="cancellationToken">Cancels the search.</param>
	/// <returns><see langword="false"/> also when the project is not open.</returns>
	Task<bool> IsRunningAsync(ProjectId project, CancellationToken cancellationToken = default);

	/// <summary>
	/// Starts the game as Launch Game does.
	/// </summary>
	/// <param name="project">The project.</param>
	/// <param name="cancellationToken">Keeps the game from starting. A game that started is not stopped.</param>
	/// <returns>
	/// The outcome; it is <see cref="OutcomeKind.Unchanged"/> when the game runs already, and refused while the levels are being built or when the engine needs a script that was not built yet.
	/// </returns>
	Task<ProjectOutcome> StartAsync(ProjectId project, CancellationToken cancellationToken = default);

	/// <summary>
	/// Stops the game when this TombIDE started it, at the wish of the user or of an extension, and waits until it has ended. A game that is stopped saves nothing.
	/// </summary>
	/// <param name="project">The project.</param>
	/// <param name="cancellationToken">Cancels the wait. A game that was told to stop still ends.</param>
	/// <returns>
	/// The outcome, with the programs that ended (<see cref="ProjectOutcome.StoppedPrograms"/>); it is <see cref="OutcomeKind.Unchanged"/> when no game runs, and refused for a game that something else started, or TombIDE itself before it was restarted.
	/// </returns>
	Task<ProjectOutcome> StopAsync(ProjectId project, CancellationToken cancellationToken = default);

	/// <summary>
	/// Finds the logs and the error reports that the game wrote. A running game can have one open, so read it with <see cref="System.IO.FileShare.ReadWrite"/>.
	/// </summary>
	/// <param name="project">The project.</param>
	/// <param name="cancellationToken">Cancels the search.</param>
	/// <returns>The full paths, the one that was written last first, or <see langword="null"/> when the project is not open.</returns>
	Task<IReadOnlyList<string>?> GetLogFilesAsync(ProjectId project, CancellationToken cancellationToken = default);
}
