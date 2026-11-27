using System.IO;
using TombIDE.Core.Projects;

namespace TombIDE.Core.LevelManager;

/// <summary>
/// Whether a level of the list can be used.
/// </summary>
public enum LevelHealth
{
	/// <summary>The level is there: its folder, and the <c>.prj2</c> file that it opens.</summary>
	Ok,

	/// <summary>The folder of the level is not there (it was moved or deleted, or its drive is gone).</summary>
	FolderMissing,

	/// <summary>The folder has no <c>.prj2</c> file of a level (none at all, or only backups of the level editor).</summary>
	NoLevelFile,

	/// <summary>The level names a <c>.prj2</c> file to open and the file is not in the folder.</summary>
	StartupFileMissing
}

/// <summary>
/// Checks the levels of a project. A level that fails the check stays in the list and is marked, so that the user decides what to do (remove it, find its folder again); the
/// legacy IDE dropped such a level from the project file when the list was filled.
/// </summary>
public static class LevelChecks
{
	/// <summary>
	/// Checks a level.
	/// </summary>
	/// <param name="level">The level.</param>
	/// <returns>How the level is.</returns>
	public static LevelHealth Check(ProjectLevel level)
	{
		if (!Directory.Exists(level.Directory))
			return LevelHealth.FolderMissing;

		if (level.StartupFile is { } startup)
			return File.Exists(Path.Combine(level.Directory, startup)) ? LevelHealth.Ok : LevelHealth.StartupFileMissing;

		return LevelFiles.FindLatest(level) is null ? LevelHealth.NoLevelFile : LevelHealth.Ok;
	}
}
