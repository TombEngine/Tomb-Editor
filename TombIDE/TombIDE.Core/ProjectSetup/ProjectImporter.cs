using NLog;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.Core.Engines;
using TombIDE.Core.LevelManager;
using TombIDE.Core.Projects;
using TombIDE.Core.Projects.Persistence;

namespace TombIDE.Core.ProjectSetup;

/// <summary>
/// Imports a project: the detection says what the folder is, the user checks the engine, the name and the folders, and the import backs up the levels when asked,
/// changes the game settings of their <c>.prj2</c> files to those of the project and writes the project file.
/// </summary>
public sealed class ProjectImporter : IProjectImporter
{
	private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

	private readonly IEngineCatalog _catalog;
	private readonly ProjectDetector _detector;
	private readonly ProjectFileWriter _writer;

	/// <summary>
	/// Creates the importer.
	/// </summary>
	/// <param name="catalog">The engines.</param>
	public ProjectImporter(IEngineCatalog catalog)
	{
		_catalog = catalog;
		_detector = new ProjectDetector(catalog);
		_writer = new ProjectFileWriter();
	}

	/// <inheritdoc/>
	public ProjectImportPlan Plan(string projectFolder)
	{
		DetectedProject detected = _detector.Detect(projectFolder);
		string[] engines = [.. detected.Engine.Engine is { } id ? [id] : detected.Engine.Candidates];
		string levels = detected.LevelsDirectory ?? Path.Combine(detected.Root, ProjectFolderNames.Levels);
		int files = Prj2Files.ListLevelFiles(levels, includeSubfolders: true).Count;

		return new ProjectImportPlan(
			detected,
			detected.Name,
			engines,
			levels,
			detected.LevelsDirectory is null,
			detected.ScriptDirectory,
			engines.Length > 0 && engines.All(candidate => !_catalog.Get(candidate).Script.AllowsCustomFolder),
			files,
			files > 0 ? LevelsBackup.NextFolder(levels) : null);
	}

	/// <inheritdoc/>
	public async Task<ProjectImportResult> ImportAsync(ImportProjectRequest request, IProgress<ProjectImportProgress>? progress = null, CancellationToken cancellationToken = default)
	{
		string name = ProjectNameRules.Require(request.Name);
		DetectedProject detected = request.Detected;

		if (!Directory.Exists(detected.Root))
			throw new ProjectSetupException(ProjectSetupProblem.FolderMissing, detected.Root, "The folder " + detected.Root + " is not there.");

		EngineDefinition engine = ResolveEngine(request);
		string root = detected.Root;
		string levels = RequireFolder(request.LevelsFolder, "levels");

		if (Project.LevelsFolderHoldsProject(levels, detected.Root))
			throw new ProjectSetupException(ProjectSetupProblem.FoldersOverlap, levels, "The levels folder " + levels + " holds the project folder; it must be the project folder or a folder inside it or beside it.");

		string? script = engine.Script.AllowsCustomFolder ? RequireFolder(request.ScriptFolder ?? detected.ScriptDirectory, "script") : null;

		if (script is not null && !Directory.Exists(script))
			throw new ProjectSetupException(ProjectSetupProblem.FolderMissing, script, "The script folder " + script + " is not there.");

		string? plugins = ResolvePlugins(engine, request, root);
		string file = Path.Combine(root, ProjectFileNames.FileNameFor(name));

		// A folder that has a project file (of any name, of this format or of TombIDE 1.x, readable or not) is a project already: it is opened, never imported a second time.
		if (FolderReader.GetFiles(root, "*" + TrprojFormat.Extension).Order(StringComparer.OrdinalIgnoreCase).FirstOrDefault() is { } existing)
			throw new ProjectSetupException(ProjectSetupProblem.ProjectFileExists, existing, "The project file " + Path.GetFileName(existing) + " is already in the folder.");

		var document = new ProjectDocument
		{
			Name = name,
			Engine = engine.Id,
			LevelsFolder = StoredPath.From(levels, root),
			ScriptFolder = script is null ? null : StoredPath.From(script, root),
			PluginsFolder = plugins is null || string.Equals(plugins, Path.Combine(root, engine.Features.PluginsFolder ?? string.Empty), StringComparison.OrdinalIgnoreCase) ? null : StoredPath.From(plugins, root)
		};

		var project = new Project(file, document, engine);
		string? backup = null;

		cancellationToken.ThrowIfCancellationRequested();

		if (request.BackupLevels && Prj2Files.ListLevelFiles(levels, includeSubfolders: true).Count > 0)
			backup = await LevelsBackup.CreateAsync(levels, cancellationToken).ConfigureAwait(false);

		_ = Directory.CreateDirectory(levels);

		if (plugins is not null)
			_ = Directory.CreateDirectory(plugins);

		(int updated, IReadOnlyList<Prj2UpdateFailure> failures, IReadOnlyList<Prj2Repair> repairs) = await UpdateGameSettingsAsync(project, levels, progress, cancellationToken).ConfigureAwait(false);

		await _writer.WriteAsync(file, document, cancellationToken).ConfigureAwait(false);

		return new ProjectImportResult(project, backup, updated, failures, repairs);
	}

	private EngineDefinition ResolveEngine(ImportProjectRequest request)
	{
		EngineChoiceProblem problem = EngineChoice.Resolve(_catalog, request.Detected.Engine, request.Engine, out EngineDefinition? engine);

		return problem switch
		{
			EngineChoiceProblem.None when engine is not null => engine,
			EngineChoiceProblem.NotChosen => throw new ProjectSetupException(ProjectSetupProblem.EngineNotChosen, null, "The files of the folder do not tell the engine, and none was chosen."),
			_ => throw new ProjectSetupException(ProjectSetupProblem.EngineNotPossible, request.Engine, "The engine " + request.Engine + " is not one that the files of the folder allow.")
		};
	}

	private static string RequireFolder(string? folder, string kind)
	{
		if (string.IsNullOrWhiteSpace(folder))
			throw new ProjectSetupException(ProjectSetupProblem.FolderNotNamed, kind, "The " + kind + " folder of the project is not named.");

		return FolderPaths.Normalize(folder.Trim());
	}

	private static string? ResolvePlugins(EngineDefinition engine, ImportProjectRequest request, string root)
	{
		if (engine.Features.PluginsFolder is not { } defaultFolder)
			return null;

		string? chosen = request.PluginsFolder ?? request.Detected.PluginsDirectory;

		return FolderPaths.Normalize(string.IsNullOrWhiteSpace(chosen) ? Path.Combine(root, defaultFolder) : chosen.Trim());
	}

	private static Task<(int Updated, IReadOnlyList<Prj2UpdateFailure> Failures, IReadOnlyList<Prj2Repair> Repairs)> UpdateGameSettingsAsync(Project project, string levels, IProgress<ProjectImportProgress>? progress, CancellationToken cancellationToken)
		=> Task.Run(() => UpdateGameSettings(project, levels, progress, cancellationToken), cancellationToken);

	private static (int Updated, IReadOnlyList<Prj2UpdateFailure> Failures, IReadOnlyList<Prj2Repair> Repairs) UpdateGameSettings(Project project, string levels, IProgress<ProjectImportProgress>? progress, CancellationToken cancellationToken)
	{
		IReadOnlyList<string> files = Prj2Files.ListLevelFiles(levels, includeSubfolders: true);
		var failures = new List<Prj2UpdateFailure>();
		var repairs = new List<Prj2Repair>();
		int updated = 0;
		int processed = 0;

		progress?.Report(new ProjectImportProgress(0, files.Count, null));

		foreach (string prj2 in files)
		{
			cancellationToken.ThrowIfCancellationRequested();

			try
			{
				Prj2UpdateResult result = Prj2GameSettings.Update(prj2, project, cancellationToken: cancellationToken);

				if (result.IsWritten)
					updated++;

				if (result.Repair is { } repair)
					repairs.Add(repair);
			}
			catch (Exception exception) when (exception is not OperationCanceledException)
			{
				// A level that cannot be read or written does not stop the import of the others; the user is told which one it was.
				s_logger.Warn(exception, "The game settings of {0} could not be updated.", prj2);
				failures.Add(new Prj2UpdateFailure(prj2, exception.Message));
			}

			processed++;
			progress?.Report(new ProjectImportProgress(processed, files.Count, prj2));
		}

		return (updated, failures, repairs);
	}
}
