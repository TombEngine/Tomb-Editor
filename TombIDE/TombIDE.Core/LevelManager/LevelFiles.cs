using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TombIDE.Core.Projects;

namespace TombIDE.Core.LevelManager;

/// <summary>
/// The <c>.prj2</c> files of a level and the one that the level opens: the file that the user chose, or else the one that was changed last.
/// </summary>
public static class LevelFiles
{
	/// <summary>
	/// Lists the <c>.prj2</c> files of a level.
	/// </summary>
	/// <param name="level">The level.</param>
	/// <param name="includeBackups">Whether the backups of the level editor are listed. They are hidden by default.</param>
	/// <returns>The names of the files, in alphabetical order.</returns>
	public static IReadOnlyList<string> List(ProjectLevel level, bool includeBackups = false)
		=> [.. (includeBackups ? Prj2Files.ListAll(level.Directory) : Prj2Files.ListLevelFiles(level.Directory)).Select(Path.GetFileName).OfType<string>()];

	/// <summary>
	/// Finds a <c>.prj2</c> file of the folder of a level by its name or its full path, backups of the level editor included, as the Level Manager lists them.
	/// </summary>
	/// <param name="level">The level.</param>
	/// <param name="file">The name of the file (the case does not count), or its full path in the folder of the level.</param>
	/// <returns>The name of the file as the folder spells it, or <see langword="null"/> when the folder has no such <c>.prj2</c> file or the path leads elsewhere.</returns>
	public static string? Find(ProjectLevel level, string file)
	{
		string wanted = file.Trim();

		if (Path.IsPathFullyQualified(wanted))
		{
			if (Path.GetDirectoryName(wanted) is not { } folder || !FolderPaths.IsSame(folder, level.Directory))
				return null;

			wanted = Path.GetFileName(wanted);
		}
		else if (Path.GetFileName(wanted) != wanted)
		{
			return null;
		}

		return List(level, includeBackups: true).FirstOrDefault(name => string.Equals(name, wanted, StringComparison.OrdinalIgnoreCase));
	}

	/// <summary>
	/// Finds the <c>.prj2</c> file of a level that was changed last, backups of the level editor left out.
	/// </summary>
	/// <param name="level">The level.</param>
	/// <returns>The name of the file, or <see langword="null"/> when the level has none (only backups, or none at all).</returns>
	public static string? FindLatest(ProjectLevel level)
		=> Prj2Files.ListLevelFiles(level.Directory)
			.OrderByDescending(static file => File.GetLastWriteTimeUtc(file))
			.ThenBy(static file => file, StringComparer.OrdinalIgnoreCase)
			.Select(Path.GetFileName)
			.FirstOrDefault();

	/// <summary>
	/// Finds the <c>.prj2</c> file that a level opens.
	/// </summary>
	/// <param name="level">The level.</param>
	/// <returns>The path of the file that the level names, or the one that was changed last when it names none; <see langword="null"/> when the file is not there.</returns>
	public static string? ResolveMain(ProjectLevel level)
	{
		string? name = level.StartupFile ?? FindLatest(level);

		if (name is null)
			return null;

		string path = Path.Combine(level.Directory, name);

		return File.Exists(path) ? path : null;
	}

	/// <summary>
	/// Chooses the file that stays selected when the backups are hidden: the one that was selected when it is not a backup, otherwise the first file that is shown.
	/// </summary>
	/// <param name="shownFiles">The names of the files that are shown (without the backups).</param>
	/// <param name="selected">The name of the file that was selected.</param>
	/// <returns>The name of the file to select, or <see langword="null"/> when no file is shown.</returns>
	public static string? SelectionWithoutBackups(IReadOnlyList<string> shownFiles, string? selected)
		=> shownFiles.FirstOrDefault(file => string.Equals(file, selected, StringComparison.OrdinalIgnoreCase)) ?? shownFiles.FirstOrDefault();
}
