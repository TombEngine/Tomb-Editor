using Nickelony.Toolkit.ArchiveExtraction;
using Nickelony.Toolkit.NativeIcons;
using NLog;
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.Core.EnginePackages;
using TombIDE.Core.Engines;
using TombIDE.Core.Extraction;
using TombIDE.Core.Launching;
using TombIDE.Core.Projects;
using TombIDE.Core.Projects.Persistence;

namespace TombIDE.Core.ProjectSetup;

/// <summary>
/// Creates a new project. The engine is installed the way its <see cref="InstallLayout"/> says (the package, the layers, the optional FLEP component, the
/// music and the original audio), the steps that are code belong to the quirks of the engine (<see cref="IEngineQuirks"/>), and nothing here knows which engine it is.
/// </summary>
public sealed class ProjectCreator : IProjectCreator
{
	private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

	private readonly IEngineCatalog _catalog;
	private readonly IArchiveExtractor _extractor;
	private readonly IEngineQuirkProvider _quirks;
	private readonly ProjectFileWriter _writer;
	private readonly IdeResources _resources;

	/// <summary>
	/// Creates the creator.
	/// </summary>
	/// <param name="catalog">The engines.</param>
	/// <param name="extractor">Extracts the archives.</param>
	/// <param name="quirks">Gives the quirks of the engine.</param>
	/// <param name="resources">Where the IDE keeps the files that a new project is made of.</param>
	public ProjectCreator(IEngineCatalog catalog, IArchiveExtractor extractor, IEngineQuirkProvider quirks, IdeResources resources)
	{
		_catalog = catalog;
		_extractor = extractor;
		_quirks = quirks;
		_resources = resources;
		_writer = new ProjectFileWriter();
	}

	/// <inheritdoc/>
	public async Task<ProjectCreationResult> CreateAsync(NewProjectRequest request, IProgress<ProjectCreationProgress>? progress = null, CancellationToken cancellationToken = default)
	{
		Plan plan = Validate(request);

		cancellationToken.ThrowIfCancellationRequested();
		progress?.Report(new ProjectCreationProgress(ProjectCreationStep.Preparing, 0.0));

		string packageFile = await request.PackageSource.AcquireAsync(request.Package, cancellationToken: cancellationToken).ConfigureAwait(false);

		var created = new List<CreatedFolder>();

		try
		{
			PrepareFolders(plan, created);
			progress?.Report(new ProjectCreationProgress(ProjectCreationStep.Preparing, 0.05));

			await ExtractAsync(plan, packageFile, progress, cancellationToken).ConfigureAwait(false);
			await FinishAsync(plan, request, progress, cancellationToken).ConfigureAwait(false);

			AddLauncher(plan, progress);

			return new ProjectCreationResult(await SaveAsync(plan, progress, cancellationToken).ConfigureAwait(false));
		}
		catch (Exception exception)
		{
			Rollback(created);

			if (exception is OperationCanceledException or ProjectSetupException)
				throw;

			s_logger.Error(exception, "Creating the project {0} failed; what the install created was removed.", plan.Request.Name);

			if (BlockedFileClassifier.IsBlockedByAnotherProgram(exception))
				throw new ProjectSetupException(ProjectSetupProblem.FileBlocked, plan.Root, "A file of the project was blocked by another program: " + exception.Message, exception);

			throw new ProjectSetupException(ProjectSetupProblem.InstallFailed, plan.Root, "The project could not be created: " + exception.Message, exception);
		}
	}

	private Plan Validate(NewProjectRequest request)
	{
		string name = ProjectNameRules.Require(request.Name);
		string root = FolderPaths.Normalize(request.ProjectFolder);

		if (!_catalog.TryGet(request.Engine, out EngineDefinition? engine))
			throw new ProjectSetupException(ProjectSetupProblem.EngineUnknown, request.Engine, "The engine '" + request.Engine + "' is not known.");

		if (!engine.OfferedForNewProjects)
			throw new ProjectSetupException(ProjectSetupProblem.EngineNotOffered, engine.Id, "New projects of " + engine.DisplayName + " are not created any more.");

		if (!_catalog.TryGet(request.Package.Engine, out EngineDefinition? packageEngine) || !ReferenceEquals(packageEngine, engine))
			throw new ProjectSetupException(ProjectSetupProblem.PackageEngineMismatch, request.Package.Engine, "The package is for another engine than " + engine.DisplayName + ".");

		if (string.Equals(Path.GetFileName(root), ProjectFolderNames.Engine, StringComparison.OrdinalIgnoreCase))
			throw new ProjectSetupException(ProjectSetupProblem.ReservedName, root, "The project folder cannot be called Engine.");

		if (request.ScriptFolder is not null && !engine.Script.AllowsCustomFolder)
			throw new ProjectSetupException(ProjectSetupProblem.ScriptFolderNotChangeable, request.ScriptFolder, "The script folder of " + engine.DisplayName + " is fixed.");

		if (request.PluginsFolder is not null && !engine.Features.SupportsPlugins)
			throw new ProjectSetupException(ProjectSetupProblem.PluginsNotSupported, request.PluginsFolder, engine.DisplayName + " has no plugins.");

		if (request.IncludeFlep && engine.Install.FlepArchive is null)
			throw new ProjectSetupException(ProjectSetupProblem.FlepNotAvailable, engine.Id, engine.DisplayName + " has no FLEP component.");

		string levels = ResolveFolder(request.LevelsFolder, Path.Combine(root, ProjectFolderNames.Levels));
		string? defaultScript = engine.Script.AllowsCustomFolder ? engine.Script.DefaultCustomFolder : null;
		string? script = engine.Script.AllowsCustomFolder ? ResolveFolder(request.ScriptFolder, Path.Combine(root, defaultScript ?? string.Empty)) : null;
		string? defaultPlugins = engine.Features.PluginsFolder;
		string? plugins = defaultPlugins is null ? null : ResolveFolder(request.PluginsFolder, Path.Combine(root, defaultPlugins));

		CheckFolders(root, levels, script, plugins);

		// The package comes from the source; the layers are files of the IDE, and a missing one is found before anything is written.
		string[] layers = [.. LayerFiles(engine, request.IncludeFlep)];

		if (layers.FirstOrDefault(static layer => !File.Exists(layer)) is { } missingLayer)
			throw new ProjectSetupException(ProjectSetupProblem.ArchiveMissing, missingLayer, "The archive " + Path.GetFileName(missingLayer) + " of the install is not there.");

		if (_quirks.For(engine).FindMissingAssets(_resources) is { } missingAssets)
		{
			s_logger.Error("The installation of TombIDE is incomplete: the folder {0} is not there, so a project of {1} cannot be created.", missingAssets, engine.DisplayName);

			throw new ProjectSetupException(ProjectSetupProblem.AssetsMissing, missingAssets, "The folder " + missingAssets + " that the install needs is not there.");
		}

		CheckOptionalInput(engine, request);

		return new Plan(request with { Name = name }, engine, root, levels, script, defaultScript is null ? null : Path.Combine(root, defaultScript), plugins, defaultPlugins is null ? null : Path.Combine(root, defaultPlugins), layers);
	}

	// The music pack and the audio of the original game are checked before anything is written, so that a wrong file does not cost the user an install that is then undone.
	private static void CheckOptionalInput(EngineDefinition engine, NewProjectRequest request)
	{
		if (request.MusicPackArchive is { } music && engine.MusicPackUrl is not null && !IsZipFile(music))
			throw new ProjectSetupException(ProjectSetupProblem.MusicPackInvalid, music, "The music pack " + Path.GetFileName(music) + " is not a zip file.");

		if (request.OriginalAudioFolder is not { } audio || engine.OriginalAudioFiles.Count == 0)
			return;

		string[] files = [.. FolderReader.GetFiles(audio, "*").Select(Path.GetFileName).OfType<string>()];
		string? missing = engine.OriginalAudioFiles.FirstOrDefault(name => !files.Contains(name, StringComparer.OrdinalIgnoreCase));

		if (missing is not null)
			throw new ProjectSetupException(ProjectSetupProblem.OriginalAudioIncomplete, missing, "The audio folder " + audio + " has no " + missing + ".");
	}

	private static bool IsZipFile(string path)
	{
		try
		{
			using ZipArchive archive = ZipFile.OpenRead(path);

			return true;
		}
		catch (Exception exception) when (exception is InvalidDataException or IOException or UnauthorizedAccessException)
		{
			return false;
		}
	}

	private IEnumerable<string> LayerFiles(EngineDefinition engine, bool includeFlep)
	{
		IEnumerable<string> layers = engine.Install.Layers;

		if (includeFlep && engine.Install.FlepArchive is { } flep)
			layers = layers.Append(flep);

		return layers.Select(layer => Path.Combine(_resources.TemplatesDirectory, layer));
	}

	private static string ResolveFolder(string? requested, string defaultFolder)
		=> FolderPaths.Normalize(string.IsNullOrWhiteSpace(requested) ? defaultFolder : requested.Trim());

	private static void CheckFolders(string root, string levels, string? script, string? plugins)
	{
		string[] chosen = [levels, .. new[] { script, plugins }.OfType<string>()];

		if (chosen.Distinct(StringComparer.OrdinalIgnoreCase).Count() != chosen.Length)
			throw new ProjectSetupException(ProjectSetupProblem.FoldersOverlap, null, "The script, levels and plugins folders must be three different folders.");

		if (!FolderOperations.IsMissingOrEmpty(root))
			throw new ProjectSetupException(ProjectSetupProblem.FolderNotEmpty, root, "The project folder " + root + " is not empty.");

		if (Project.LevelsFolderHoldsProject(levels, root))
			throw new ProjectSetupException(ProjectSetupProblem.FoldersOverlap, levels, "The levels folder " + levels + " holds the project folder.");

		foreach (string folder in chosen)
		{
			// A folder inside the new project is empty by then, whatever it is called; the ones outside must be empty now.
			if (!FolderPaths.IsSameOrInside(folder, root) && !FolderOperations.IsMissingOrEmpty(folder))
				throw new ProjectSetupException(ProjectSetupProblem.FolderNotEmpty, folder, "The folder " + folder + " is not empty.");

			if (string.Equals(folder, root, StringComparison.OrdinalIgnoreCase))
				throw new ProjectSetupException(ProjectSetupProblem.FoldersOverlap, folder, "A folder of the project cannot be the project folder.");
		}
	}

	private static void PrepareFolders(Plan plan, List<CreatedFolder> created)
	{
		foreach (string folder in new[] { plan.Root, plan.Levels, plan.Script, plan.Plugins }.OfType<string>())
		{
			try
			{
				PrepareFolder(folder, created);
			}
			catch (Exception exception) when (BlockedFileClassifier.IsAccessDenied(exception))
			{
				// Nothing was extracted yet, so this is the folder's permissions and not a program that blocked a file.
				throw new ProjectSetupException(ProjectSetupProblem.FolderNotWritable, folder, "The folder " + folder + " cannot be written to: " + exception.Message, exception);
			}
		}
	}

	private static void PrepareFolder(string folder, List<CreatedFolder> created)
	{
		if (Directory.Exists(folder))
		{
			// The folders were checked before the package was acquired, which can take a while: a folder that got files meanwhile (another program, a second TombIDE that
			// creates into it) is refused now, because the undo of a failed install empties a folder that was there.
			if (!FolderOperations.IsMissingOrEmpty(folder))
				throw new ProjectSetupException(ProjectSetupProblem.FolderNotEmpty, folder, "The folder " + folder + " is not empty.");

			// A folder that was there and empty is kept when the install is undone, with nothing in it.
			created.Add(new CreatedFolder(folder, WasThere: true));

			return;
		}

		created.Add(new CreatedFolder(folder, WasThere: false));
		_ = Directory.CreateDirectory(folder);
	}

	private async Task ExtractAsync(Plan plan, string packageFile, IProgress<ProjectCreationProgress>? progress, CancellationToken cancellationToken)
	{
		// The manifest of a package is for the IDE; it is not a file of the project.
		var options = new ArchiveExtractionOptions { ShouldExtract = static name => !string.Equals(name, PackageFiles.ManifestEntryName, StringComparison.OrdinalIgnoreCase) };
		var extractionProgress = new Progress<ArchiveExtractionProgress>(report
			=> progress?.Report(new ProjectCreationProgress(ProjectCreationStep.Extracting, 0.05 + (0.8 * report.Processed / Math.Max(1, report.Total)))));

		_ = await _extractor.ExtractArchivesAsync([packageFile, .. plan.Layers], plan.Root, options, extractionProgress, cancellationToken).ConfigureAwait(false);

		// The archives hold the script and plugins folders under their default names. A folder that the user chose elsewhere receives what they put in the default one.
		Relocate(plan.DefaultScript, plan.Script);
		Relocate(plan.DefaultPlugins, plan.Plugins);
	}

	private static void Relocate(string? defaultFolder, string? chosenFolder)
	{
		if (defaultFolder is null || chosenFolder is null || string.Equals(defaultFolder, chosenFolder, StringComparison.OrdinalIgnoreCase) || !Directory.Exists(defaultFolder))
			return;

		FolderOperations.MoveContents(defaultFolder, chosenFolder);
	}

	private async Task FinishAsync(Plan plan, NewProjectRequest request, IProgress<ProjectCreationProgress>? progress, CancellationToken cancellationToken)
	{
		progress?.Report(new ProjectCreationProgress(ProjectCreationStep.Finishing, 0.85));

		string engineRoot = EngineRootOf(plan.Root);

		foreach (string folder in plan.Engine.Install.CreatedFolders)
			_ = Directory.CreateDirectory(Path.Combine(engineRoot, folder));

		if (request.MusicPackArchive is { } music && plan.Engine.MusicPackUrl is not null)
			_ = await _extractor.ExtractArchivesAsync([music], engineRoot, cancellationToken: cancellationToken).ConfigureAwait(false);

		if (request.OriginalAudioFolder is { } audio && plan.Engine.OriginalAudioFiles.Count > 0)
			CopyOriginalAudio(plan.Engine, audio, Path.Combine(engineRoot, plan.Engine.Install.OriginalAudioFolder));

		cancellationToken.ThrowIfCancellationRequested();

		string scriptDirectory = plan.Script ?? Path.Combine(engineRoot, plan.Engine.Script.FixedFolder ?? string.Empty);

		await _quirks.For(plan.Engine).AfterInstallAsync(new InstallContext(plan.Engine, plan.Root, engineRoot, scriptDirectory, _resources), cancellationToken).ConfigureAwait(false);
	}

	private static void CopyOriginalAudio(EngineDefinition engine, string sourceFolder, string audioFolder)
	{
		_ = Directory.CreateDirectory(audioFolder);

		foreach (string name in engine.OriginalAudioFiles)
		{
			string source = FolderReader.GetFiles(sourceFolder, "*").First(file => string.Equals(Path.GetFileName(file), name, StringComparison.OrdinalIgnoreCase));

			File.Copy(source, Path.Combine(audioFolder, Path.GetFileName(source)), overwrite: true);
		}
	}

	private void AddLauncher(Plan plan, IProgress<ProjectCreationProgress>? progress)
	{
		progress?.Report(new ProjectCreationProgress(ProjectCreationStep.AddingLauncher, 0.95));

		string launcher = Path.Combine(plan.Root, "PLAY.exe");

		IconImageSet icon = IcoCodec.Decode(File.ReadAllBytes(Path.Combine(_resources.TemplatesDirectory, plan.Engine.Install.LauncherIcon)));

		// The launcher is published with its icon already in it, so there is no moment when it is a launcher without one.
		LauncherFile.Publish(launcher, _resources.LauncherFile, icon);
		File.Copy(_resources.SplashSettingsFile, Path.Combine(EngineRootOf(plan.Root), "splash.xml"), overwrite: true);
	}

	private async Task<Project> SaveAsync(Plan plan, IProgress<ProjectCreationProgress>? progress, CancellationToken cancellationToken)
	{
		progress?.Report(new ProjectCreationProgress(ProjectCreationStep.Saving, 0.98));

		var document = new ProjectDocument
		{
			Name = plan.Request.Name,
			Engine = plan.Engine.Id,
			LevelsFolder = StoredPath.From(plan.Levels, plan.Root),
			ScriptFolder = plan.Script is null ? null : StoredPath.From(plan.Script, plan.Root),
			PluginsFolder = plan.Plugins is null || string.Equals(plan.Plugins, plan.DefaultPlugins, StringComparison.OrdinalIgnoreCase) ? null : StoredPath.From(plan.Plugins, plan.Root)
		};

		string file = Path.Combine(plan.Root, ProjectFileNames.FileNameFor(plan.Request.Name));
		var project = new Project(file, document, plan.Engine);

		// A package that lacks a file of the engine makes a project that cannot open; that is found here and not by the user.
		if (project.FindProblem() is { } problem)
			throw new ProjectSetupException(ProjectSetupProblem.PackageIncomplete, problem.ToString(), "The project is not complete after the install: " + problem + ".");

		await _writer.WriteAsync(file, document, cancellationToken).ConfigureAwait(false);

		progress?.Report(new ProjectCreationProgress(ProjectCreationStep.Saving, 1.0));

		return project;
	}

	private static string EngineRootOf(string root)
	{
		string engineFolder = Path.Combine(root, ProjectFolderNames.Engine);

		return Directory.Exists(engineFolder) ? engineFolder : root;
	}

	private static void Rollback(List<CreatedFolder> created)
	{
		foreach (CreatedFolder folder in created.AsEnumerable().Reverse())
		{
			if (folder.WasThere)
				FolderOperations.TryDeleteContents(folder.Path);
			else
				FolderOperations.TryDeleteFolder(folder.Path);
		}
	}

	private sealed record Plan(
		NewProjectRequest Request,
		EngineDefinition Engine,
		string Root,
		string Levels,
		string? Script,
		string? DefaultScript,
		string? Plugins,
		string? DefaultPlugins,
		string[] Layers);

	private sealed record CreatedFolder(string Path, bool WasThere);
}
