using System;
using System.Threading;
using System.Threading.Tasks;

namespace TombIDE.Core.ProjectSetup;

/// <summary>
/// Imports a folder that has a game project in it, but no project file, as a project of the IDE.
/// </summary>
public interface IProjectImporter
{
	/// <summary>
	/// Looks at a folder and tells what an import of it would use and do.
	/// </summary>
	/// <param name="projectFolder">The project folder: the folder with the launcher, the <c>Engine</c> folder, or the engine files.</param>
	/// <returns>The plan for the import page. It only reads.</returns>
	ProjectImportPlan Plan(string projectFolder);

	/// <summary>
	/// Imports the project. Optionally the <c>.prj2</c> files of the levels folder are backed up first; then their game settings are changed to those of the project, and the project
	/// file is written. The levels themselves are found when the project is opened.
	/// </summary>
	/// <param name="request">What the user chose.</param>
	/// <param name="progress">Receives the progress of the update of the <c>.prj2</c> files.</param>
	/// <param name="cancellationToken">A token that cancels the import between two files; the project file is not written then, and the files that were done keep their new settings.</param>
	/// <returns>The project and what was done.</returns>
	/// <exception cref="ProjectSetupException">The request is not valid.</exception>
	/// <exception cref="OperationCanceledException">The token was canceled.</exception>
	Task<ProjectImportResult> ImportAsync(ImportProjectRequest request, IProgress<ProjectImportProgress>? progress = null, CancellationToken cancellationToken = default);
}
