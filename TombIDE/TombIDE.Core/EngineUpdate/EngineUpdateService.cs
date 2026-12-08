using Nickelony.Toolkit.ArchiveExtraction;
using Nickelony.Toolkit.AsyncCoordination.Threading;
using NLog;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.Core.EnginePackages;
using TombIDE.Core.Engines;
using TombIDE.Core.Extraction;
using TombIDE.Core.ProjectSetup;
using TombIDE.Core.Projects;

namespace TombIDE.Core.EngineUpdate;

/// <summary>
/// Updates the engine of a project (plan step 3.6). What is replaced, from which version on, and which archives of the IDE go with it is data of the engine (<see cref="UpdateRules"/>); the steps
/// that are code belong to its quirks (<see cref="IEngineQuirks.AfterUpdateAsync"/>, which regenerates the API stubs of the Tomb Engine). Nothing here knows which engine it is.
/// </summary>
public sealed class EngineUpdateService : IEngineUpdateService
{
	private const int MaxLockedFilesListed = 10;

	private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

	private readonly IEngineCatalog _catalog;
	private readonly IArchiveExtractor _extractor;
	private readonly IEngineQuirkProvider _quirks;
	private readonly IdeResources _resources;
	private readonly IGameProcessProbe _probe;
	private readonly IInstalledVersionSource _versions;
	private readonly TimeProvider _time;

	/// <summary>
	/// Creates the service.
	/// </summary>
	/// <param name="catalog">The engines, which tell what a package is for.</param>
	/// <param name="extractor">Extracts the archives.</param>
	/// <param name="quirks">Gives the quirks of the engine.</param>
	/// <param name="resources">Where the IDE keeps the archives that go with an update.</param>
	/// <param name="probe">Finds the programs of the project that are running.</param>
	/// <param name="versions">Reads the installed version of the engine.</param>
	/// <param name="time">The clock that names the backup folder, or <see langword="null"/> for the system clock.</param>
	public EngineUpdateService(
		IEngineCatalog catalog,
		IArchiveExtractor extractor,
		IEngineQuirkProvider quirks,
		IdeResources resources,
		IGameProcessProbe probe,
		IInstalledVersionSource versions,
		TimeProvider? time = null)
	{
		_catalog = catalog;
		_extractor = extractor;
		_quirks = quirks;
		_resources = resources;
		_probe = probe;
		_versions = versions;
		_time = time ?? TimeProvider.System;
	}

	/// <inheritdoc/>
	public async Task<EngineUpdateStatus> GetStatusAsync(Project project, IEnginePackageSource source, CancellationToken cancellationToken = default)
	{
		EngineDefinition engine = project.Engine;
		Version installed = _versions.ReadInstalled(project);

		if (engine.Update is not { } rules)
			return new(engine, installed, Latest: null, EngineUpdateState.NotSupported, BlockReason: null, Package: null, []);

		EnginePackage? package = await FindPackageAsync(engine, source, cancellationToken).ConfigureAwait(false);
		Version? latest = package is null ? null : await new PackageVersionReader(_extractor).ReadAsync(package, engine, cancellationToken).ConfigureAwait(false);

		if (package is null || latest is null)
			return new(engine, installed, latest, EngineUpdateState.PackageUnavailable, BlockReason: null, package, []);

		if (!rules.CanUpdateFrom(installed))
			return new(engine, installed, latest, EngineUpdateState.Blocked, rules.BelowMinimumReason, package, []);

		EngineUpdateState state = latest > installed ? EngineUpdateState.Available : latest == installed ? EngineUpdateState.UpToDate : EngineUpdateState.NewerThanPackage;

		return new(engine, installed, latest, state, BlockReason: null, package, rules.ListReplacedPaths(installed, latest));
	}

	/// <inheritdoc/>
	public Task<IReadOnlyList<UpdateBlocker>> CheckPreflightAsync(Project project, EngineUpdateStatus status, CancellationToken cancellationToken = default)
	{
		UpdateRules rules = RequireRules(status);

		return Task.Run(() => FindBlockers(project, rules, status, cancellationToken), cancellationToken);
	}

	/// <inheritdoc/>
	public async Task<EngineUpdateResult> UpdateAsync(
		Project project,
		EngineUpdateStatus status,
		IEnginePackageSource source,
		IProgress<EngineUpdateProgress>? progress = null,
		CancellationToken cancellationToken = default)
	{
		UpdateRules rules = RequireApplicable(status);
		EnginePackage package = status.Package ?? throw new EngineUpdateException(EngineUpdateProblem.NotApplicable, "The status has no package.");
		Version latest = status.Latest ?? throw new EngineUpdateException(EngineUpdateProblem.NotApplicable, "The status has no version of the package.");

		progress?.Report(new EngineUpdateProgress(EngineUpdateStep.Checking, 0.0));

		IReadOnlyList<UpdateBlocker> blockers = await Task.Run(() => FindBlockers(project, rules, status, cancellationToken), cancellationToken).ConfigureAwait(false);

		if (blockers.Count > 0)
			throw new EngineUpdateException(EngineUpdateProblem.Blocked, "The update cannot start: " + string.Join("; ", blockers.Select(static blocker => blocker.Kind + " " + blocker.Detail)) + ".") { Blockers = blockers };

		cancellationToken.ThrowIfCancellationRequested();
		progress?.Report(new EngineUpdateProgress(EngineUpdateStep.Acquiring, 0.05));

		string packageFile = await AcquireAsync(package, source, progress, cancellationToken).ConfigureAwait(false);

		(string[] replacingLayers, string[] missingLayers) = ResolveLayers(rules);
		IReadOnlyList<UpdatePath> paths = [.. rules.Paths.Where(path => path.AppliesTo(status.Installed, latest))];

		UpdateWorkset workset = ReadWorkset(project, paths, packageFile, replacingLayers, missingLayers);
		string backupName = ChooseBackupName(status.Installed);

		cancellationToken.ThrowIfCancellationRequested();
		progress?.Report(new EngineUpdateProgress(EngineUpdateStep.BackingUp, 0.35));

		string backupFolder = MakeBackup(workset, Path.Combine(project.Root, ProjectFolderNames.UpdateBackups), backupName, progress, cancellationToken);

		// The files are replaced as a whole: the token is not looked at from here on, because a half-replaced engine is worse than a finished update.
		progress?.Report(new EngineUpdateProgress(EngineUpdateStep.Replacing, 0.55));

		await ReplaceAsync(project, workset, paths, packageFile, replacingLayers, missingLayers, backupFolder, progress).ConfigureAwait(false);

		progress?.Report(new EngineUpdateProgress(EngineUpdateStep.Finishing, 0.95));

		IReadOnlyList<string> warnings = await FinishAsync(project, latest).ConfigureAwait(false);

		progress?.Report(new EngineUpdateProgress(EngineUpdateStep.Finishing, 1.0));

		return new EngineUpdateResult(status.Installed, latest, backupFolder, status.ReplacedPaths, warnings);
	}

	private static UpdateRules RequireRules(EngineUpdateStatus status)
		=> status.Engine.Update ?? throw new EngineUpdateException(EngineUpdateProblem.NotSupported, "The engine " + status.Engine.DisplayName + " has no update.");

	private static UpdateRules RequireApplicable(EngineUpdateStatus status)
	{
		UpdateRules rules = RequireRules(status);

		return status.CanApply
			? rules
			: throw new EngineUpdateException(EngineUpdateProblem.NotApplicable, "The engine cannot be updated while its state is " + status.State + ".");
	}

	private async Task<EnginePackage?> FindPackageAsync(EngineDefinition engine, IEnginePackageSource source, CancellationToken cancellationToken)
	{
		try
		{
			IReadOnlyList<EnginePackage> packages = await source.ListAsync(cancellationToken).ConfigureAwait(false);

			return packages.FirstOrDefault(package => _catalog.TryGet(package.Engine, out EngineDefinition? packageEngine) && ReferenceEquals(packageEngine, engine));
		}
		catch (PackageException exception)
		{
			s_logger.Warn(exception, "The packages of " + source.Name + " cannot be listed.");

			return null;
		}
	}

	// The preflight check works without the package: it looks at the folders and files that the rules name, so that the update page can show the blockers before anything is downloaded.
	private IReadOnlyList<UpdateBlocker> FindBlockers(Project project, UpdateRules rules, EngineUpdateStatus status, CancellationToken cancellationToken)
	{
		var blockers = new List<UpdateBlocker>();
		string engineFolder = Path.Combine(project.Root, ProjectFolderNames.Engine);

		if (!Directory.Exists(engineFolder))
		{
			blockers.Add(new UpdateBlocker(UpdateBlockerKind.EngineFolderMissing, engineFolder));

			return blockers;
		}

		if (_probe.FindRunning(project.Root) is { Count: > 0 } running)
			blockers.Add(new UpdateBlocker(UpdateBlockerKind.GameRunning, string.Join(", ", running)));

		Version latest = status.Latest ?? status.Installed;
		int locked = 0;

		foreach (string file in ReplacedFiles(engineFolder, rules.Paths.Where(path => path.AppliesTo(status.Installed, latest))))
		{
			cancellationToken.ThrowIfCancellationRequested();

			UpdateBlockerKind? kind = TestWritable(file);

			if (kind is null || ++locked > MaxLockedFilesListed)
				continue;

			blockers.Add(new UpdateBlocker(kind.Value, Path.GetRelativePath(project.Root, file)));
		}

		return blockers;
	}

	private static IEnumerable<string> ReplacedFiles(string engineFolder, IEnumerable<UpdatePath> paths)
	{
		foreach (UpdatePath path in paths)
		{
			if (path.Pattern.StartsWith("*.", StringComparison.Ordinal))
			{
				foreach (string file in FolderReader.GetFiles(engineFolder, path.Pattern, includeSubfolders: true))
					yield return file;

				continue;
			}

			string target = Path.Combine(engineFolder, path.Pattern);

			if (File.Exists(target))
			{
				yield return target;
			}
			else if (Directory.Exists(target))
			{
				foreach (string file in FolderReader.GetFiles(target, "*", includeSubfolders: true))
					yield return file;
			}
		}
	}

	private static UpdateBlockerKind? TestWritable(string file)
	{
		try
		{
			using var stream = new FileStream(file, FileMode.Open, FileAccess.ReadWrite, FileShare.None);

			return null;
		}
		catch (UnauthorizedAccessException)
		{
			return UpdateBlockerKind.NotWritable;
		}
		catch (IOException)
		{
			return UpdateBlockerKind.FileLocked;
		}
	}

	private static async Task<string> AcquireAsync(EnginePackage package, IEnginePackageSource source, IProgress<EngineUpdateProgress>? progress, CancellationToken cancellationToken)
	{
		var acquiring = progress is null ? null : new ImmediateProgress<double>(fraction => progress.Report(new EngineUpdateProgress(EngineUpdateStep.Acquiring, ProgressMath.Scale(0.05, 0.35, fraction))));

		try
		{
			return await source.AcquireAsync(package, acquiring, cancellationToken).ConfigureAwait(false);
		}
		catch (PackageException exception)
		{
			throw new EngineUpdateException(EngineUpdateProblem.PackageUnusable, "The package of " + package.Engine + " cannot be used: " + exception.Message, exception);
		}
	}

	private (string[] Replacing, string[] Missing) ResolveLayers(UpdateRules rules)
	{
		string[] replacing = [.. rules.ReplacingLayers.Select(layer => Path.Combine(_resources.TemplatesDirectory, layer))];
		string[] missing = [.. rules.MissingResourceLayers.Select(layer => Path.Combine(_resources.TemplatesDirectory, layer))];

		if (replacing.Concat(missing).FirstOrDefault(static file => !File.Exists(file)) is { } absent)
			throw new EngineUpdateException(EngineUpdateProblem.PackageUnusable, "The archive " + Path.GetFileName(absent) + " of the update is not there.");

		return (replacing, missing);
	}

	private static ZipArchive OpenArchive(string path)
	{
		try
		{
			// ZipFile.OpenRead closes the file when it is not a zip file; a stream handed to the ZipArchive constructor stays open until the finalizer runs, and the file stays locked.
			return ZipFile.OpenRead(path);
		}
		catch (Exception exception) when (exception is InvalidDataException or IOException or UnauthorizedAccessException)
		{
			throw new EngineUpdateException(EngineUpdateProblem.PackageUnusable, "The archive " + Path.GetFileName(path) + " cannot be read: " + exception.Message, exception);
		}
	}

	// The archives are open while the workset is worked out, and every one that was opened is closed again, also when a later one cannot be read.
	private static UpdateWorkset ReadWorkset(Project project, IReadOnlyList<UpdatePath> paths, string packageFile, string[] replacingLayers, string[] missingLayers)
	{
		var archives = new List<ZipArchive>();

		try
		{
			foreach (string path in replacingLayers.Prepend(packageFile).Concat(missingLayers))
				archives.Add(OpenArchive(path));

			IEnumerable<ZipArchiveEntry> package = archives[0].Entries;
			IEnumerable<ZipArchiveEntry> replacing = archives.Skip(1).Take(replacingLayers.Length).SelectMany(static archive => archive.Entries);
			IEnumerable<ZipArchiveEntry> missing = archives.Skip(1 + replacingLayers.Length).SelectMany(static archive => archive.Entries);

			return UpdateWorkset.Create(project.Root, paths, package, replacing, missing);
		}
		catch (InvalidDataException exception)
		{
			throw new EngineUpdateException(EngineUpdateProblem.PackageUnusable, "An archive of the update cannot be used: " + exception.Message, exception);
		}
		finally
		{
			foreach (ZipArchive archive in archives)
				archive.Dispose();
		}
	}

	private string ChooseBackupName(Version installed)
		=> _time.GetLocalNow().ToString("yyyy-MM-dd HH-mm-ss", CultureInfo.InvariantCulture) + " from " + installed;

	private static string MakeBackup(UpdateWorkset workset, string parentFolder, string name, IProgress<EngineUpdateProgress>? progress, CancellationToken cancellationToken)
	{
		int total = Math.Max(workset.BackupFiles.Count, 1);

		try
		{
			return UpdateBackup.Create(workset, parentFolder, name, done => progress?.Report(new EngineUpdateProgress(EngineUpdateStep.BackingUp, ProgressMath.Scale(0.35, 0.55, (double)done / total))), cancellationToken);
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			s_logger.Error(exception, "The backup of the engine update could not be made.");

			throw new EngineUpdateException(EngineUpdateProblem.BackupFailed, "The backup of the engine files could not be made: " + exception.Message, exception);
		}
	}

	private async Task ReplaceAsync(
		Project project,
		UpdateWorkset workset,
		IReadOnlyList<UpdatePath> paths,
		string packageFile,
		string[] replacingLayers,
		string[] missingLayers,
		string backupFolder,
		IProgress<EngineUpdateProgress>? progress)
	{
		try
		{
			foreach (string folder in workset.DeleteFolders)
				Directory.Delete(folder, recursive: true);

			var extraction = progress is null ? null : new ImmediateProgress<ArchiveExtractionProgress>(step => progress.Report(new EngineUpdateProgress(EngineUpdateStep.Replacing, ProgressMath.Scale(0.55, 0.95, (double)step.Processed / Math.Max(step.Total, 1)))));

			_ = await _extractor.ExtractArchivesAsync([packageFile], project.Root, new ArchiveExtractionOptions { ShouldExtract = entry => paths.Any(path => path.Matches(entry)) }, extraction).ConfigureAwait(false);

			if (replacingLayers.Length > 0)
				_ = await _extractor.ExtractArchivesAsync(replacingLayers, project.Root).ConfigureAwait(false);

			if (missingLayers.Length > 0)
				_ = await _extractor.ExtractArchivesAsync(missingLayers, project.Root, new ArchiveExtractionOptions { Overwrite = false }).ConfigureAwait(false);
		}
		catch (Exception exception)
		{
			s_logger.Error(exception, "Replacing the engine files failed; the previous files are put back.");

			bool restored = UpdateBackup.Restore(workset, backupFolder);

			if (restored)
				UpdateBackup.Delete(backupFolder);

			// An antivirus that scans a new executable is the usual reason for one file to fail, and the user can do something about it.
			bool blocked = BlockedFileClassifier.IsBlockedByAnotherProgram(exception);

			throw new EngineUpdateException(
				blocked ? EngineUpdateProblem.ReplacingBlocked : EngineUpdateProblem.ReplacingFailed,
				(blocked ? "A file of the engine was blocked by another program: " : "The engine files could not be replaced: ") + exception.Message,
				exception)
			{
				IsRestored = restored,
				BackupFolder = restored ? null : backupFolder,
				BlockedFolder = blocked ? project.EngineRoot : null
			};
		}
	}

	private async Task<IReadOnlyList<string>> FinishAsync(Project project, Version newVersion)
	{
		try
		{
			return await _quirks.For(project.Engine).AfterUpdateAsync(new UpdateContext(project, newVersion, _resources)).ConfigureAwait(false);
		}
		catch (Exception exception)
		{
			// The files of the engine are in place: a step after them that fails is a warning, not a reason to undo the update.
			s_logger.Error(exception, "The step after the engine update failed.");

			return [exception.Message];
		}
	}
}
