using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.Core.EnginePackages;
using TombIDE.Core.Projects;

namespace TombIDE.Core.EngineUpdate;

/// <summary>
/// Updates the engine of a project from the latest package (plan step 3.6): the status for the engine item, the preflight check, and the update with its backup and its recovery.
/// </summary>
public interface IEngineUpdateService
{
	/// <summary>
	/// Compares the installed version of the engine with the latest package that a source offers.
	/// </summary>
	/// <param name="project">The project.</param>
	/// <param name="source">Where the packages come from.</param>
	/// <param name="cancellationToken">A token that cancels the check.</param>
	/// <returns>The status. A source that cannot be read gives <see cref="EngineUpdateState.PackageUnavailable"/>; it does not throw.</returns>
	Task<EngineUpdateStatus> GetStatusAsync(Project project, IEnginePackageSource source, CancellationToken cancellationToken = default);

	/// <summary>
	/// Runs the preflight check: the project has an <c>Engine</c> folder, no program of the project runs, and the files that the update replaces can be written to.
	/// </summary>
	/// <param name="project">The project.</param>
	/// <param name="status">The status that the user is about to confirm.</param>
	/// <param name="cancellationToken">A token that cancels the check.</param>
	/// <returns>Every blocker that was found; an empty list when the update can start.</returns>
	Task<IReadOnlyList<UpdateBlocker>> CheckPreflightAsync(Project project, EngineUpdateStatus status, CancellationToken cancellationToken = default);

	/// <summary>
	/// Applies the update. The preflight check runs again; the files that the update replaces are copied into a backup folder of the project; then they are replaced. When replacing fails the
	/// files are put back from the backup. The update can be canceled until the files start to be replaced.
	/// </summary>
	/// <param name="project">The project.</param>
	/// <param name="status">The status that the user confirmed (<see cref="EngineUpdateStatus.CanApply"/>).</param>
	/// <param name="source">The source that offered the package of <paramref name="status"/>.</param>
	/// <param name="progress">Receives the progress.</param>
	/// <param name="cancellationToken">A token that cancels the update before the files are replaced; nothing is changed then.</param>
	/// <returns>What the update did.</returns>
	/// <exception cref="EngineUpdateException">The update cannot be done or failed; <see cref="EngineUpdateException.Problem"/> says why.</exception>
	/// <exception cref="OperationCanceledException">The token was canceled before the files were replaced.</exception>
	Task<EngineUpdateResult> UpdateAsync(
		Project project,
		EngineUpdateStatus status,
		IEnginePackageSource source,
		IProgress<EngineUpdateProgress>? progress = null,
		CancellationToken cancellationToken = default);
}
