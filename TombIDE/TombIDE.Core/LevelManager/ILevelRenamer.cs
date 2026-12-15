using System;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.Core.Projects;

namespace TombIDE.Core.LevelManager;

/// <summary>
/// Renames a level of a project.
/// </summary>
public interface ILevelRenamer
{
	/// <summary>
	/// Renames a level, and its folder when asked to. A name that is unchanged with a folder that has the name already changes nothing; a name that is unchanged with a folder that
	/// has another name renames the folder only. When the project file cannot be written the folder is renamed back.
	/// </summary>
	/// <param name="project">The project.</param>
	/// <param name="level">The level, as the project lists it.</param>
	/// <param name="request">What the user chose.</param>
	/// <param name="cancellationToken">A token that cancels the rename before the folder is moved.</param>
	/// <returns>The project with the renamed level, and whether the studio has to rename the entries of the scripts.</returns>
	/// <exception cref="LevelOperationException">The name is empty, a level or a folder of the name exists, the level is not listed, its folder is external, or in use.</exception>
	Task<LevelRenameResult> RenameAsync(Project project, ProjectLevel level, LevelRenameRequest request, CancellationToken cancellationToken = default);

	/// <summary>
	/// Renames a level of a project that can be renamed meanwhile (the project of a session); the project file is written through the project as it is when the write has its turn.
	/// </summary>
	/// <param name="currentProject">Gives the project as it is now.</param>
	/// <param name="level">The level, as the project lists it.</param>
	/// <param name="request">What the user chose.</param>
	/// <param name="cancellationToken">A token that cancels the rename before the folder is moved.</param>
	/// <returns>The project with the renamed level, and whether the studio has to rename the entries of the scripts.</returns>
	/// <exception cref="LevelOperationException">The name is empty, a level or a folder of the name exists, the level is not listed, its folder is external, or in use.</exception>
	Task<LevelRenameResult> RenameAsync(Func<Project> currentProject, ProjectLevel level, LevelRenameRequest request, CancellationToken cancellationToken = default);
}
