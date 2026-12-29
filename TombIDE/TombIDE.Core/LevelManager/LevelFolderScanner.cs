using NLog;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.Core.Engines;
using TombIDE.Core.ProjectSetup;
using TombIDE.Core.Projects;
using TombIDE.Core.Sessions;

namespace TombIDE.Core.LevelManager;

/// <summary>
/// The scan of the levels folder when a project is opened. Every folder in the levels folder that the project does not list yet and that has
/// a <c>.prj2</c> file of a level (not a backup of the level editor) becomes a level of the project, named after its folder, and the game settings of its files are set to those of the project. The files behind a
/// link, and those of a folder with another level in it, keep their settings: such a folder stays when its level leaves the list (<see cref="LevelRemovalPlan"/>), so the level can come back again and again. Folders
/// that have only backups are skipped. A <c>.prj2</c> file that lies directly in the levels folder is not a level; the scan reports it, so that the user can be warned.
/// </summary>
public sealed class LevelFolderScanner : ILevelFolderScanner
{
	private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

	private readonly IProjectDocumentWriter _documents;

	/// <summary>
	/// Creates the service with a write gate of its own. The dependency injection container gives every service the same gate instead.
	/// </summary>
	public LevelFolderScanner()
		: this(new ProjectDocumentWriter(EngineCatalog.BuiltIn))
	{ }

	/// <summary>
	/// Creates the service.
	/// </summary>
	/// <param name="documents">The writer that every change of a project file goes through.</param>
	public LevelFolderScanner(IProjectDocumentWriter documents)
		=> _documents = documents;

	/// <inheritdoc/>
	public Task<LevelScanResult> ScanAsync(Project project, bool updateGameSettings = true, IProgress<LevelScanProgress>? progress = null, CancellationToken cancellationToken = default)
		=> ScanAsync(() => project, updateGameSettings, progress, cancellationToken);

	/// <inheritdoc/>
	public async Task<LevelScanResult> ScanAsync(Func<Project> currentProject, bool updateGameSettings = true, IProgress<LevelScanProgress>? progress = null, CancellationToken cancellationToken = default)
	{
		Project project = currentProject();
		string levelsFolder = project.LevelsDirectory;

		if (!Directory.Exists(levelsFolder))
			return new LevelScanResult(project, [], [], [], []);

		LevelScan scan = await Task.Run(() => Scan(project, levelsFolder, updateGameSettings, progress, cancellationToken), cancellationToken).ConfigureAwait(false);

		if (scan.Added.Count == 0)
			return new LevelScanResult(project, [], scan.StrayFiles, scan.Failures, scan.Repairs);

		// What was listed since the scan started is not listed twice.
		ProjectDocument document = await _documents.UpdateAsync(
			currentProject,
			current => current with { Levels = [.. current.Levels, .. scan.Added.Where(added => !LevelRecords.IsListed(current, project.Root, added.Folder))] },
			cancellationToken).ConfigureAwait(false);

		return new LevelScanResult(currentProject().WithDocument(document), scan.Added, scan.StrayFiles, scan.Failures, scan.Repairs);
	}

	private static LevelScan Scan(Project project, string levelsFolder, bool updateGameSettings, IProgress<LevelScanProgress>? progress, CancellationToken cancellationToken)
	{
		var listed = new HashSet<string>(project.Document.Levels.Select(level => StoredPath.Resolve(level.Folder, project.Root)), StringComparer.OrdinalIgnoreCase);
		string[] folders = [.. FolderReader.GetFolders(levelsFolder).Select(Path.TrimEndingDirectorySeparator).Order(StringComparer.OrdinalIgnoreCase)];
		var added = new List<LevelEntry>();
		var failures = new List<Prj2UpdateFailure>();
		var repairs = new List<Prj2Repair>();
		int processed = 0;

		progress?.Report(new LevelScanProgress(0, folders.Length, null));

		foreach (string folder in folders)
		{
			cancellationToken.ThrowIfCancellationRequested();

			if (!listed.Contains(folder) && ListedAsLevel(folder, project, updateGameSettings, failures, repairs, cancellationToken) is { } level)
				added.Add(level);

			processed++;
			progress?.Report(new LevelScanProgress(processed, folders.Length, folder));
		}

		return new LevelScan(added, Prj2Files.ListAll(levelsFolder), failures, repairs);
	}

	// The level of a folder that is not known yet, or null when the folder is not a level: it has no .prj2 file, or only backups of the level editor.
	private static LevelEntry? ListedAsLevel(string folder, Project project, bool updateGameSettings, List<Prj2UpdateFailure> failures, List<Prj2Repair> repairs, CancellationToken cancellationToken)
	{
		if (Prj2Files.ListLevelFiles(folder).Count == 0)
			return null;

		var entry = new LevelEntry(Path.GetFileName(folder), StoredPath.From(folder, project.Root), null);

		if (updateGameSettings && LevelRemovalPlan.For(project, LevelRecords.ToLevel(project, entry)).RecyclesFolder)
		{
			foreach (string prj2 in Prj2Files.ListLevelFiles(folder))
			{
				cancellationToken.ThrowIfCancellationRequested();

				try
				{
					if (Prj2GameSettings.Update(prj2, project, cancellationToken: cancellationToken).Repair is { } repair)
						repairs.Add(repair);
				}
				catch (Exception exception) when (exception is not OperationCanceledException)
				{
					// A level that cannot be read does not stop the scan of the others; it is reported, and the level is listed anyway so that the user can see it.
					s_logger.Warn(exception, "The game settings of {0} could not be updated.", prj2);
					failures.Add(new Prj2UpdateFailure(prj2, exception.Message));
				}
			}
		}

		return entry;
	}

	private sealed record LevelScan(List<LevelEntry> Added, IReadOnlyList<string> StrayFiles, List<Prj2UpdateFailure> Failures, List<Prj2Repair> Repairs);
}
