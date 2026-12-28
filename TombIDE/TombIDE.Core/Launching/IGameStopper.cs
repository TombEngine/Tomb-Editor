using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.Core.Projects;

namespace TombIDE.Core.Launching;

/// <summary>
/// Stops the game of a project: the programs that run from its engine folder, and its launcher.
/// </summary>
public interface IGameStopper
{
	/// <summary>
	/// Stops every program that runs from the engine folder of a project, and its launcher, with the programs that they started, and waits for each to end.
	/// </summary>
	/// <param name="project">The project.</param>
	/// <param name="wait">How long to wait for each program to end after it was told to stop.</param>
	/// <param name="cancellationToken">A token that cancels the waits; the programs that were told to stop are stopped anyway.</param>
	/// <returns>The programs that were stopped and the ones that could not be.</returns>
	Task<GameStopResult> StopAsync(Project project, TimeSpan wait, CancellationToken cancellationToken = default);

	/// <summary>
	/// Stops the game of a project as <see cref="StopAsync"/> does, but only the programs that TombIDE started, or that were started by them. A game or a tool that the user started another way goes on.
	/// </summary>
	/// <param name="project">The project.</param>
	/// <param name="wait">How long to wait for each program to end after it was told to stop.</param>
	/// <param name="cancellationToken">A token that cancels the waits; the programs that were told to stop are stopped anyway.</param>
	/// <returns>The programs that were stopped and the ones that could not be.</returns>
	Task<GameStopResult> StopStartedAsync(Project project, TimeSpan wait, CancellationToken cancellationToken = default);
}

/// <summary>
/// What stopping the game did.
/// </summary>
/// <param name="Stopped">The file names of the programs that were stopped (<c>TombEngine.exe</c>); empty when none ran.</param>
/// <param name="Failed">The file names of the programs that could not be stopped, or did not end in time.</param>
public sealed record GameStopResult(IReadOnlyList<string> Stopped, IReadOnlyList<string> Failed);
