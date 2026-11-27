using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.Core.LevelManager;

namespace TombIDE.Core.ProjectSetup;

/// <summary>
/// The backup that an import offers before it changes the game settings of the levels: the <c>.prj2</c> files of the levels folder, copied with their folders into a folder
/// of the same name with <c>_BACKUP</c> added. Backups of the level editor and files of other kinds are not copied.
/// </summary>
public static class LevelsBackup
{
	/// <summary>
	/// Finds the folder that the next backup of a levels folder would be made in: <c>&lt;folder&gt;_BACKUP</c>, then <c>&lt;folder&gt;_BACKUP_2</c>, <c>_BACKUP_3</c> and so on,
	/// the first that is free.
	/// </summary>
	/// <param name="levelsFolder">The levels folder.</param>
	/// <returns>The path of the backup folder.</returns>
	public static string NextFolder(string levelsFolder)
	{
		string baseName = Path.TrimEndingDirectorySeparator(Path.GetFullPath(levelsFolder)) + "_BACKUP";
		string candidate = baseName;

		for (int number = 2; Directory.Exists(candidate) || File.Exists(candidate); number++)
			candidate = baseName + "_" + number;

		return candidate;
	}

	/// <summary>
	/// Makes the backup.
	/// </summary>
	/// <param name="levelsFolder">The levels folder.</param>
	/// <param name="cancellationToken">A token that cancels the copy; the backup folder is deleted then.</param>
	/// <returns>The backup folder.</returns>
	/// <exception cref="IOException">A file cannot be copied; the backup folder is deleted.</exception>
	public static Task<string> CreateAsync(string levelsFolder, CancellationToken cancellationToken = default)
		=> Task.Run(() => Create(Path.TrimEndingDirectorySeparator(Path.GetFullPath(levelsFolder)), cancellationToken), cancellationToken);

	private static string Create(string levelsFolder, CancellationToken cancellationToken)
	{
		string backup = NextFolder(levelsFolder);

		try
		{
			_ = Directory.CreateDirectory(backup);

			foreach (string directory in FolderReader.GetFolders(levelsFolder).SelectMany(static folder => new[] { folder }.Concat(Subfolders(folder))))
				_ = Directory.CreateDirectory(Path.Combine(backup, Path.GetRelativePath(levelsFolder, directory)));

			foreach (string file in Prj2Files.ListLevelFiles(levelsFolder, includeSubfolders: true))
			{
				cancellationToken.ThrowIfCancellationRequested();

				File.Copy(file, Path.Combine(backup, Path.GetRelativePath(levelsFolder, file)));
			}
		}
		catch (Exception)
		{
			FolderOperations.TryDeleteFolder(backup);

			throw;
		}

		return backup;
	}

	private static string[] Subfolders(string folder)
		=> Directory.Exists(folder) ? [.. Directory.EnumerateDirectories(folder, "*", SearchOption.AllDirectories)] : [];
}
