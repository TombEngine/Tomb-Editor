using System;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.Core.Projects;

namespace TombIDE.Core.LevelManager;

/// <summary>
/// Imports a level into a project.
/// </summary>
public interface ILevelImporter
{
	/// <summary>
	/// Imports a level from a <c>.prj2</c> file: copies it (or the selected files of its folder) into a new folder of the levels folder, or lists the folder where it is. The game
	/// settings of the files are set to those of the project (when keeping the folder in place only when the request says so). When the copy fails or is canceled, the folder
	/// that it made is removed.
	/// </summary>
	/// <param name="project">The project.</param>
	/// <param name="request">What the user chose.</param>
	/// <param name="progress">Receives the progress of the copy and the update.</param>
	/// <param name="cancellationToken">A token that cancels the import between two files.</param>
	/// <returns>The project with the imported level, the level, and the request to register it in the scripts when asked for.</returns>
	/// <exception cref="LevelOperationException">A name is not valid, the file cannot be imported, or the folder of the level has files in it.</exception>
	/// <exception cref="OperationCanceledException">The token was canceled.</exception>
	Task<LevelImportResult> ImportAsync(Project project, ImportLevelRequest request, IProgress<LevelImportProgress>? progress = null, CancellationToken cancellationToken = default);

	/// <summary>
	/// Imports a level into a project that can be renamed meanwhile (the project of a session): the project file is written through the project as it is when the write has its turn.
	/// </summary>
	/// <param name="currentProject">Gives the project as it is now.</param>
	/// <param name="request">What the user chose.</param>
	/// <param name="progress">Receives the progress of the copy and the update.</param>
	/// <param name="cancellationToken">A token that cancels the import between two files.</param>
	/// <returns>The project with the imported level, the level, and the request to register it in the scripts when asked for.</returns>
	/// <exception cref="LevelOperationException">A name is not valid, the file cannot be imported, or the folder of the level has files in it.</exception>
	/// <exception cref="OperationCanceledException">The token was canceled.</exception>
	Task<LevelImportResult> ImportAsync(Func<Project> currentProject, ImportLevelRequest request, IProgress<LevelImportProgress>? progress = null, CancellationToken cancellationToken = default);
}
