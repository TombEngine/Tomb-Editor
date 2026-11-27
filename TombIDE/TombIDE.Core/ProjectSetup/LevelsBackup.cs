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
	private const int MaxNameAttempts = 100;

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

	// The files are copied into a folder of this backup alone, which gets its name when the copy is complete: a backup folder that is there (another import of the same folder at the same
	// time) is never written into or deleted, and a failed or canceled backup leaves nothing under a backup name.
	private static string Create(string levelsFolder, CancellationToken cancellationToken)
	{
		string staging = levelsFolder + "_BACKUP.incomplete-" + Guid.NewGuid().ToString("N");

		try
		{
			_ = Directory.CreateDirectory(staging);

			foreach (string directory in FolderReader.GetFolders(levelsFolder).SelectMany(static folder => new[] { folder }.Concat(Subfolders(folder))))
				_ = Directory.CreateDirectory(Path.Combine(staging, Path.GetRelativePath(levelsFolder, directory)));

			foreach (string file in Prj2Files.ListLevelFiles(levelsFolder, includeSubfolders: true))
			{
				cancellationToken.ThrowIfCancellationRequested();

				File.Copy(file, Path.Combine(staging, Path.GetRelativePath(levelsFolder, file)));
			}

			return Publish(staging, levelsFolder);
		}
		catch
		{
			FolderOperations.TryDeleteFolder(staging);

			throw;
		}
	}

	// Directory.Move fails when the target is there, so two backups never get the same name.
	private static string Publish(string staging, string levelsFolder)
	{
		for (int attempt = 0; attempt < MaxNameAttempts; attempt++)
		{
			string backup = NextFolder(levelsFolder);

			try
			{
				Directory.Move(staging, backup);

				return backup;
			}
			catch (IOException) when (Directory.Exists(backup) || File.Exists(backup))
			{
				// Another backup took the name in the meantime.
			}
		}

		throw new IOException("No free name for the backup of " + levelsFolder + ".");
	}

	private static string[] Subfolders(string folder)
		=> Directory.Exists(folder) ? [.. Directory.EnumerateDirectories(folder, "*", SearchOption.AllDirectories)] : [];
}
