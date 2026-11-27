using System;
using System.Threading;
using System.Threading.Tasks;

namespace TombIDE.Core.ProjectSetup;

/// <summary>
/// Creates a new project: the folders, the engine from its package, the launcher and the project file.
/// </summary>
public interface IProjectCreator
{
	/// <summary>
	/// Creates a project. Everything that is checkable is checked before the first file is written; when the install fails or is canceled, what it created is removed again.
	/// </summary>
	/// <param name="request">What the user chose.</param>
	/// <param name="progress">Receives the progress of the install.</param>
	/// <param name="cancellationToken">A token that cancels the install.</param>
	/// <returns>The new project.</returns>
	/// <exception cref="ProjectSetupException">The request is not valid, or the install failed (<see cref="ProjectSetupProblem.InstallFailed"/>).</exception>
	/// <exception cref="OperationCanceledException">The token was canceled; what was created is removed.</exception>
	Task<ProjectCreationResult> CreateAsync(NewProjectRequest request, IProgress<ProjectCreationProgress>? progress = null, CancellationToken cancellationToken = default);
}
