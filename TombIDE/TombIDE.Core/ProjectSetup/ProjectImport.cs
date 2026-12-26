using System.Collections.Generic;
using TombIDE.Core.Engines;
using TombIDE.Core.Projects;

namespace TombIDE.Core.ProjectSetup;

/// <summary>
/// What the import page of a folder shows before the user decides: what the detection found, with the folders the project would use and what an import would do to the levels
/// folder.
/// </summary>
/// <param name="Detected">What the detection found in the folder.</param>
/// <param name="Name">The suggested name of the project: the name of the folder.</param>
/// <param name="Engines">The ids of the engines that the files leave: one when the engine was detected, several when the user has to choose.</param>
/// <param name="LevelsFolder">The levels folder: the one that exists (<c>Levels</c>, or <c>maps</c>), or the <c>Levels</c> folder of the project as a suggestion.</param>
/// <param name="LevelsFolderIsSuggested">Whether <paramref name="LevelsFolder"/> is a suggestion because the project has no levels folder yet.</param>
/// <param name="ScriptFolder">The script folder that was found, or <see langword="null"/> when none was.</param>
/// <param name="ScriptFolderIsFixed">Whether the script folder is fixed by the engine, so that the user cannot choose it.</param>
/// <param name="Prj2FileCount">The number of <c>.prj2</c> files that are not backups below the levels folder: an import changes their game settings.</param>
/// <param name="BackupFolder">The folder that a backup of the levels folder would be made in; <see langword="null"/> when there is nothing to back up.</param>
public sealed record ProjectImportPlan(
	DetectedProject Detected,
	string Name,
	IReadOnlyList<string> Engines,
	string LevelsFolder,
	bool LevelsFolderIsSuggested,
	string? ScriptFolder,
	bool ScriptFolderIsFixed,
	int Prj2FileCount,
	string? BackupFolder);

/// <summary>
/// What the user chose for an import.
/// </summary>
public sealed record ImportProjectRequest
{
	/// <summary>What the detection found in the folder.</summary>
	public required DetectedProject Detected { get; init; }

	/// <summary>The name of the project, as the user typed it.</summary>
	public required string Name { get; init; }

	/// <summary>The id of the engine; required when the detection left several (<see cref="ProjectImportPlan.Engines"/>), and then it is one of them.</summary>
	public string? Engine { get; init; }

	/// <summary>The levels folder. It is created when it is not there.</summary>
	public required string LevelsFolder { get; init; }

	/// <summary>The script folder of an engine whose script folder the user chooses, or <see langword="null"/> for the one that was found. An engine with a fixed script folder ignores it.</summary>
	public string? ScriptFolder { get; init; }

	/// <summary>The plugins folder of an engine with plugins, or <see langword="null"/> for the one that was found or the default one.</summary>
	public string? PluginsFolder { get; init; }

	/// <summary>Whether the <c>.prj2</c> files of the levels folder are copied into a backup folder before their game settings change.</summary>
	public bool BackupLevels { get; init; }
}

/// <summary>
/// What an import did.
/// </summary>
/// <param name="Project">The imported project.</param>
/// <param name="BackupFolder">The folder of the backup of the levels, or <see langword="null"/> when none was made.</param>
/// <param name="Prj2FilesUpdated">The number of <c>.prj2</c> files whose game settings were changed.</param>
/// <param name="Failures">The <c>.prj2</c> files that could not be updated; the import went on without them.</param>
/// <param name="Repairs">The <c>.prj2</c> files whose level was repaired when it was updated; the user is told about them.</param>
public sealed record ProjectImportResult(Project Project, string? BackupFolder, int Prj2FilesUpdated, IReadOnlyList<Prj2UpdateFailure> Failures, IReadOnlyList<Prj2Repair> Repairs);

/// <summary>
/// A <c>.prj2</c> file whose game settings could not be changed.
/// </summary>
/// <param name="FilePath">The file.</param>
/// <param name="Message">What went wrong, for the log.</param>
public sealed record Prj2UpdateFailure(string FilePath, string Message);

/// <summary>
/// A <c>.prj2</c> file of an older version of the level editor whose level was changed when it was read.
/// </summary>
/// <param name="FilePath">The file.</param>
/// <param name="Message">What was changed and where, in the words of the level editor (<see cref="TombLib.LevelData.Level.RepairMessage"/>).</param>
public sealed record Prj2Repair(string FilePath, string Message);

/// <summary>
/// What an update of the game settings of a <c>.prj2</c> file did.
/// </summary>
/// <param name="IsWritten">Whether the file was written; a file that has the settings already is not.</param>
/// <param name="Repair">The repair that the written file holds, or <see langword="null"/> when the level needed none.</param>
public sealed record Prj2UpdateResult(bool IsWritten, Prj2Repair? Repair);

/// <summary>
/// How far an import is.
/// </summary>
/// <param name="Processed">The number of <c>.prj2</c> files that are done.</param>
/// <param name="Total">The number of <c>.prj2</c> files of the import.</param>
/// <param name="CurrentFile">The file that was done last, or <see langword="null"/> before the first one.</param>
public sealed record ProjectImportProgress(int Processed, int Total, string? CurrentFile);
