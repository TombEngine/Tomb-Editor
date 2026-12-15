using System;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.Core.Projects;

namespace TombIDE.Core.LevelManager;

/// <summary>
/// Changes the list of levels of a project.
/// </summary>
public interface ILevelList
{
	/// <summary>
	/// Moves a level to another position of the list.
	/// </summary>
	/// <param name="project">The project.</param>
	/// <param name="level">The level, as the project lists it.</param>
	/// <param name="newIndex">The position that the level gets; a position outside of the list is the first or the last.</param>
	/// <param name="cancellationToken">A token that cancels the write before the project file is replaced.</param>
	/// <returns>The project with the new order; the project that was given when the level stays where it is.</returns>
	/// <exception cref="LevelOperationException">The project does not list the level.</exception>
	Task<Project> MoveAsync(Project project, ProjectLevel level, int newIndex, CancellationToken cancellationToken = default);

	/// <summary>
	/// Moves a level of a project that can be renamed meanwhile (the project of a session); the project file is written through the project as it is when the write has its turn.
	/// </summary>
	/// <param name="currentProject">Gives the project as it is now.</param>
	/// <param name="level">The level, as the project lists it.</param>
	/// <param name="newIndex">The position that the level gets; a position outside of the list is the first or the last.</param>
	/// <param name="cancellationToken">A token that cancels the write before the project file is replaced.</param>
	/// <returns>The project with the new order.</returns>
	/// <exception cref="LevelOperationException">The project does not list the level.</exception>
	Task<Project> MoveAsync(Func<Project> currentProject, ProjectLevel level, int newIndex, CancellationToken cancellationToken = default);

	/// <summary>
	/// Moves a level up or down the list (<c>Alt+Up</c>, <c>Alt+Down</c>).
	/// </summary>
	/// <param name="project">The project.</param>
	/// <param name="level">The level, as the project lists it.</param>
	/// <param name="offset">The number of positions: negative moves it up.</param>
	/// <param name="cancellationToken">A token that cancels the write before the project file is replaced.</param>
	/// <returns>The project with the new order.</returns>
	/// <exception cref="LevelOperationException">The project does not list the level.</exception>
	Task<Project> MoveByAsync(Project project, ProjectLevel level, int offset, CancellationToken cancellationToken = default);

	/// <summary>
	/// Moves a level up or down the list of a project that can be renamed meanwhile (the project of a session).
	/// </summary>
	/// <param name="currentProject">Gives the project as it is now.</param>
	/// <param name="level">The level, as the project lists it.</param>
	/// <param name="offset">The number of positions: negative moves it up.</param>
	/// <param name="cancellationToken">A token that cancels the write before the project file is replaced.</param>
	/// <returns>The project with the new order.</returns>
	/// <exception cref="LevelOperationException">The project does not list the level.</exception>
	Task<Project> MoveByAsync(Func<Project> currentProject, ProjectLevel level, int offset, CancellationToken cancellationToken = default);

	/// <summary>
	/// Removes a level from the list. The folder of a level inside the levels folder can be moved into the recycle bin; the folder of an external level is never touched.
	/// </summary>
	/// <param name="project">The project.</param>
	/// <param name="level">The level, as the project lists it.</param>
	/// <param name="deleteFiles">Whether the folder is moved into the recycle bin. When it cannot be moved the level stays in the list.</param>
	/// <param name="cancellationToken">A token that cancels the removal before it starts.</param>
	/// <returns>The project without the level.</returns>
	/// <exception cref="LevelOperationException">The project does not list the level, the folder is external, or in use.</exception>
	Task<LevelRemovalResult> RemoveAsync(Project project, ProjectLevel level, bool deleteFiles, CancellationToken cancellationToken = default);

	/// <summary>
	/// Removes a level from the list of a project that can be renamed meanwhile (the project of a session).
	/// </summary>
	/// <param name="currentProject">Gives the project as it is now.</param>
	/// <param name="level">The level, as the project lists it.</param>
	/// <param name="deleteFiles">Whether the folder is moved into the recycle bin. When it cannot be moved the level stays in the list.</param>
	/// <param name="cancellationToken">A token that cancels the removal before it starts.</param>
	/// <returns>The project without the level.</returns>
	/// <exception cref="LevelOperationException">The project does not list the level, the folder is external, or in use.</exception>
	Task<LevelRemovalResult> RemoveAsync(Func<Project> currentProject, ProjectLevel level, bool deleteFiles, CancellationToken cancellationToken = default);

	/// <summary>
	/// Chooses the <c>.prj2</c> file that a level opens: a file of its folder, or the one that was changed last.
	/// </summary>
	/// <param name="project">The project.</param>
	/// <param name="level">The level, as the project lists it.</param>
	/// <param name="fileName">The name of the file, or <see langword="null"/> for the file that was changed last.</param>
	/// <param name="cancellationToken">A token that cancels the write before the project file is replaced.</param>
	/// <returns>The project and the level with the choice.</returns>
	/// <exception cref="LevelOperationException">The project does not list the level, or the file is not a <c>.prj2</c> file in its folder.</exception>
	Task<LevelFileChange> SetMainFileAsync(Project project, ProjectLevel level, string? fileName, CancellationToken cancellationToken = default);

	/// <summary>
	/// Chooses the <c>.prj2</c> file that a level of a project that can be renamed meanwhile (the project of a session) opens.
	/// </summary>
	/// <param name="currentProject">Gives the project as it is now.</param>
	/// <param name="level">The level, as the project lists it.</param>
	/// <param name="fileName">The name of the file, or <see langword="null"/> for the file that was changed last.</param>
	/// <param name="cancellationToken">A token that cancels the write before the project file is replaced.</param>
	/// <returns>The project and the level with the choice.</returns>
	/// <exception cref="LevelOperationException">The project does not list the level, or the file is not a <c>.prj2</c> file in its folder.</exception>
	Task<LevelFileChange> SetMainFileAsync(Func<Project> currentProject, ProjectLevel level, string? fileName, CancellationToken cancellationToken = default);
}
