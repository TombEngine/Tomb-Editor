using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.Core.ProjectSetup;
using TombIDE.Core.Projects;

namespace TombIDE.Core.LevelManager;

/// <summary>
/// Finds the levels in the levels folder that the project does not list yet.
/// </summary>
public interface ILevelFolderScanner
{
	/// <summary>
	/// Scans the levels folder of a project. The levels that are found are added to the project file.
	/// </summary>
	/// <param name="project">The project.</param>
	/// <param name="updateGameSettings">Whether the game settings of the <c>.prj2</c> files of a new level are set to those of the project. The files behind a link are never changed (<see cref="LevelScanResult.KeptSettings"/>).</param>
	/// <param name="progress">Receives the progress of the scan, one report for each folder.</param>
	/// <param name="cancellationToken">A token that cancels the scan; the project file is not written then.</param>
	/// <returns>The project with its new levels, and what the scan found.</returns>
	Task<LevelScanResult> ScanAsync(Project project, bool updateGameSettings = true, IProgress<LevelScanProgress>? progress = null, CancellationToken cancellationToken = default);

	/// <summary>
	/// Scans the levels folder of a project that can be renamed meanwhile (the project of a session): the project file is written through the project as it is when the write has its turn.
	/// </summary>
	/// <param name="currentProject">Gives the project as it is now.</param>
	/// <param name="updateGameSettings">Whether the game settings of the <c>.prj2</c> files of a new level are set to those of the project. The files behind a link are never changed (<see cref="LevelScanResult.KeptSettings"/>).</param>
	/// <param name="progress">Receives the progress of the scan, one report for each folder.</param>
	/// <param name="cancellationToken">A token that cancels the scan; the project file is not written then.</param>
	/// <returns>The project with its new levels, and what the scan found.</returns>
	Task<LevelScanResult> ScanAsync(Func<Project> currentProject, bool updateGameSettings = true, IProgress<LevelScanProgress>? progress = null, CancellationToken cancellationToken = default);
}

/// <summary>
/// What a scan of the levels folder found.
/// </summary>
/// <param name="Project">The project, with the new levels in its document; the project that was scanned when nothing was found.</param>
/// <param name="AddedLevels">The levels that were added to the project, in the order of their folders.</param>
/// <param name="StrayPrj2Files">The <c>.prj2</c> files that lie directly in the levels folder, backups included: they belong in a folder of their own, and the user is warned about them.</param>
/// <param name="Failures">The <c>.prj2</c> files whose game settings could not be updated.</param>
/// <param name="Repairs">The <c>.prj2</c> files whose level was repaired when it was updated; the user is told about them.</param>
public sealed record LevelScanResult(Project Project, IReadOnlyList<LevelEntry> AddedLevels, IReadOnlyList<string> StrayPrj2Files, IReadOnlyList<Prj2UpdateFailure> Failures, IReadOnlyList<Prj2Repair> Repairs)
{
	/// <summary>
	/// Gets the added levels that can be built for another game: their folders are links, so their files were left alone, and the files do not have the game settings of the project.
	/// </summary>
	public IReadOnlyList<LevelEntry> KeptSettings { get; init; } = [];
}

/// <summary>
/// How far a scan of the levels folder is.
/// </summary>
/// <param name="Processed">The number of folders that are done.</param>
/// <param name="Total">The number of folders in the levels folder.</param>
/// <param name="CurrentFolder">The folder that was done last, or <see langword="null"/> before the first one.</param>
public sealed record LevelScanProgress(int Processed, int Total, string? CurrentFolder);
