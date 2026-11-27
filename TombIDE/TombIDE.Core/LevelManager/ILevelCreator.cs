using System;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.Core.Projects;

namespace TombIDE.Core.LevelManager;

/// <summary>
/// Creates a level in a project.
/// </summary>
public interface ILevelCreator
{
	/// <summary>
	/// Creates a level. When the creation fails or is canceled, what it created is removed again.
	/// </summary>
	/// <param name="project">The project.</param>
	/// <param name="request">What the user chose.</param>
	/// <param name="cancellationToken">A token that cancels the creation.</param>
	/// <returns>The project with the new level, the level, and the request to register it in the scripts when asked for.</returns>
	/// <exception cref="LevelOperationException">A name is not valid, or the folder of the level has files in it.</exception>
	/// <exception cref="OperationCanceledException">The token was canceled.</exception>
	Task<LevelCreationResult> CreateAsync(Project project, NewLevelRequest request, CancellationToken cancellationToken = default);
}
