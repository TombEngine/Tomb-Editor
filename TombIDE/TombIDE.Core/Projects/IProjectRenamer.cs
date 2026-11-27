using System;
using System.Threading;
using System.Threading.Tasks;

namespace TombIDE.Core.Projects;

/// <summary>
/// Renames a project.
/// </summary>
public interface IProjectRenamer
{
	/// <summary>
	/// Renames a project, and its project folder when asked to. A name that is unchanged with a folder that has the name already changes nothing; a name that is unchanged with a
	/// folder that has another name renames the folder only.
	/// </summary>
	/// <param name="project">The project.</param>
	/// <param name="newName">The new name, as the user typed it.</param>
	/// <param name="renameFolder">Whether the project folder is renamed after the sanitized name.</param>
	/// <param name="cancellationToken">A token that cancels the rename before the project file is replaced; a folder that was renamed is renamed back.</param>
	/// <returns>The renamed project and what changed.</returns>
	/// <exception cref="ProjectSetup.ProjectSetupException">The name is empty or is <c>Engine</c>.</exception>
	/// <exception cref="ProjectChangeException">A folder with the new name exists, the folder is in use, or the project file cannot be written.</exception>
	/// <exception cref="OperationCanceledException">The token was canceled.</exception>
	Task<ProjectRenameResult> RenameAsync(Project project, string newName, bool renameFolder, CancellationToken cancellationToken = default);
}
