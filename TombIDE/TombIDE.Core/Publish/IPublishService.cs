using System;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.Core.Projects;

namespace TombIDE.Core.Publish;

/// <summary>
/// Makes the release archive of a project (plan step 3.8): the files of the engine that the engine record says are shipped, the launcher, and a README. The per-project state folder of
/// the Scripting Studio (<c>.tide</c>) never ships.
/// </summary>
public interface IPublishService
{
	/// <summary>
	/// Suggests the file name of the archive: the name of the project with its spaces made underscores, and <c>.zip</c> (Spec 2.9.8).
	/// </summary>
	/// <param name="project">The project.</param>
	/// <returns>The file name, without a folder; characters that a file name cannot have are removed.</returns>
	string SuggestFileName(Project project);

	/// <summary>
	/// Works out what the archive will contain, for the page that shows it before the archive is made.
	/// </summary>
	/// <param name="project">The project.</param>
	/// <param name="cancellationToken">A token that cancels the listing.</param>
	/// <returns>The plan. The archive may be made of nothing at all: <see cref="PublishPlan.FileCount"/> is then 0.</returns>
	Task<PublishPlan> PlanAsync(Project project, CancellationToken cancellationToken = default);

	/// <summary>
	/// Works out what the archive will contain for a project that can be renamed meanwhile (the project of a session): the project is asked for when the listing starts.
	/// </summary>
	/// <param name="currentProject">Gives the project as it is now.</param>
	/// <param name="cancellationToken">A token that cancels the listing.</param>
	/// <returns>The plan.</returns>
	Task<PublishPlan> PlanAsync(Func<Project> currentProject, CancellationToken cancellationToken = default);

	/// <summary>
	/// Writes the archive. It is written beside its final place and moved there when it is done, so that a canceled or failed publish leaves no partial archive, and does not touch an archive
	/// that was already there.
	/// </summary>
	/// <param name="project">The project.</param>
	/// <param name="request">The output file and the README.</param>
	/// <param name="progress">Receives the progress after every file.</param>
	/// <param name="cancellationToken">A token that cancels the publish; the partial archive is deleted.</param>
	/// <returns>What was written.</returns>
	/// <exception cref="PublishException">The archive cannot be written.</exception>
	/// <exception cref="OperationCanceledException">The token was canceled.</exception>
	Task<PublishResult> PublishAsync(Project project, PublishRequest request, IProgress<PublishProgress>? progress = null, CancellationToken cancellationToken = default);

	/// <summary>
	/// Writes the archive of a project that can be renamed meanwhile (the project of a session): the project is asked for when the files are listed, so a page that was open while the project
	/// was renamed publishes the files where they are now.
	/// </summary>
	/// <param name="currentProject">Gives the project as it is now.</param>
	/// <param name="request">The output file and the README.</param>
	/// <param name="progress">Receives the progress after every file.</param>
	/// <param name="cancellationToken">A token that cancels the publish; the partial archive is deleted.</param>
	/// <returns>What was written.</returns>
	/// <exception cref="PublishException">The archive cannot be written.</exception>
	/// <exception cref="OperationCanceledException">The token was canceled.</exception>
	Task<PublishResult> PublishAsync(Func<Project> currentProject, PublishRequest request, IProgress<PublishProgress>? progress = null, CancellationToken cancellationToken = default);
}
