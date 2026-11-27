using System.IO;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.Core.Engines;
using TombIDE.Core.Projects.Persistence;

namespace TombIDE.Core.Projects;

/// <summary>
/// Opens a project (plan step 3.3): reads the project file, migrates the XML format, and tells what is wrong with the project. A project whose file or folder is gone is not an
/// exception: the result says where the nearest folder is that still exists, so that the user can browse to the new place (<see cref="ProjectRelocation"/>).
/// </summary>
public sealed class ProjectOpener : IProjectOpener
{
	private readonly IEngineCatalog _catalog;
	private readonly ProjectFileReader _reader;
	private readonly ProjectMigrator _migrator;

	/// <summary>
	/// Creates the opener.
	/// </summary>
	/// <param name="catalog">The engines that a project can name.</param>
	public ProjectOpener(IEngineCatalog catalog)
	{
		_catalog = catalog;
		_reader = new ProjectFileReader(catalog);
		_migrator = new ProjectMigrator(catalog);
	}

	/// <inheritdoc/>
	public async Task<ProjectOpenResult> OpenAsync(string projectFilePath, CancellationToken cancellationToken = default)
	{
		string path = Path.GetFullPath(projectFilePath);

		if (!File.Exists(path))
			return Missing(path);

		try
		{
			ProjectFileContent content = _reader.Read(path);
			ProjectMigrationResult? migration = null;
			ProjectDocument document = content.Document;

			if (content.Format == ProjectFileFormat.LegacyXml)
			{
				migration = await _migrator.MigrateAsync(path, cancellationToken).ConfigureAwait(false);
				path = migration.ProjectFilePath;
				document = migration.Document;
			}

			var project = new Project(path, document, _catalog.Get(document.Engine));

			return new ProjectOpenResult { Status = ProjectOpenStatus.Opened, Project = project, Problem = project.FindProblem(), Migration = migration };
		}
		catch (ProjectFileException exception)
		{
			return new ProjectOpenResult { Status = ProjectOpenStatus.Unreadable, FileError = exception };
		}
	}

	private static ProjectOpenResult Missing(string path)
	{
		string folder = Path.GetDirectoryName(path) ?? string.Empty;

		return new ProjectOpenResult
		{
			Status = ProjectOpenStatus.FileMissing,
			FolderExists = Directory.Exists(folder),
			NearestExistingFolder = ProjectRelocation.FindNearestExistingFolder(folder)
		};
	}
}
