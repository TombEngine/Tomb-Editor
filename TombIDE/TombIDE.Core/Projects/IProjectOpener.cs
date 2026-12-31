using System.Threading;
using System.Threading.Tasks;

namespace TombIDE.Core.Projects;

/// <summary>
/// Opens a project from its project file.
/// </summary>
public interface IProjectOpener
{
	/// <summary>
	/// Opens a project. A project file of the XML format of the older releases is migrated first (the old file is kept as a backup, see
	/// <see cref="Persistence.ProjectMigrator"/>); nothing else is written.
	/// </summary>
	/// <param name="projectFilePath">The path of the project file.</param>
	/// <param name="cancellationToken">A token that cancels the migration before the new file is written.</param>
	/// <returns>The project, or why there is none. A project with a problem is still given.</returns>
	Task<ProjectOpenResult> OpenAsync(string projectFilePath, CancellationToken cancellationToken = default);
}
