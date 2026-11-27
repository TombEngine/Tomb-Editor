using NLog;
using System;
using System.IO;
using System.Linq;
using System.Threading;

namespace TombIDE.Core.EngineUpdate;

/// <summary>
/// The backup of an update: a copy of every file that the update replaces or deletes, under the same relative paths as in the project, in a folder of its own inside the project folder. It
/// also undoes an update that failed: the files that the update created are removed, and the files of the backup are copied back.
/// </summary>
internal static class UpdateBackup
{
	private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

	/// <summary>
	/// Copies the files that the update replaces into a new backup folder. A backup that cannot be completed is deleted again.
	/// </summary>
	/// <param name="workset">What the update touches.</param>
	/// <param name="backupFolder">The folder of this backup. It must not exist.</param>
	/// <param name="onFileCopied">Called after every file, with the number of files that are done.</param>
	/// <param name="cancellationToken">A token that stops the copy; the partial backup is deleted.</param>
	public static void Create(UpdateWorkset workset, string backupFolder, Action<int> onFileCopied, CancellationToken cancellationToken)
	{
		_ = Directory.CreateDirectory(backupFolder);

		try
		{
			int done = 0;

			foreach (string file in workset.BackupFiles)
			{
				cancellationToken.ThrowIfCancellationRequested();

				string target = Path.Combine(backupFolder, Path.GetRelativePath(workset.Root, file));

				_ = Directory.CreateDirectory(Path.GetDirectoryName(target) ?? backupFolder);
				File.Copy(file, target, overwrite: false);
				onFileCopied(++done);
			}
		}
		catch (Exception)
		{
			Delete(backupFolder);

			throw;
		}
	}

	/// <summary>
	/// Deletes a backup folder, and the folder that holds the backups of the project when it is empty then.
	/// </summary>
	/// <param name="backupFolder">The backup folder.</param>
	public static void Delete(string backupFolder)
	{
		FolderOperations.TryDeleteFolder(backupFolder);

		string? parent = Path.GetDirectoryName(backupFolder);

		if (parent is not null && Directory.Exists(parent) && !Directory.EnumerateFileSystemEntries(parent).Any())
			FolderOperations.TryDeleteFolder(parent);
	}

	/// <summary>
	/// Puts the project back as it was before the update: the files that the update created are deleted (and the folders it made, when they are empty) and the files of the backup are
	/// copied back over what is there.
	/// </summary>
	/// <param name="workset">What the update touched.</param>
	/// <param name="backupFolder">The backup folder.</param>
	/// <returns><see langword="true"/> when every file was put back; <see langword="false"/> when something could not be, in which case the backup folder has the previous files.</returns>
	public static bool Restore(UpdateWorkset workset, string backupFolder)
	{
		bool complete = true;

		foreach (string file in workset.CreatedFiles)
			complete &= TryDelete(file);

		foreach (string file in workset.BackupFiles)
		{
			string source = Path.Combine(backupFolder, Path.GetRelativePath(workset.Root, file));

			try
			{
				_ = Directory.CreateDirectory(Path.GetDirectoryName(file) ?? workset.Root);
				File.Copy(source, file, overwrite: true);
			}
			catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
			{
				s_logger.Error(exception, "The file \"" + file + "\" could not be restored from the backup.");
				complete = false;
			}
		}

		foreach (string folder in workset.CreatedFolders.Where(Directory.Exists))
		{
			if (!Directory.EnumerateFileSystemEntries(folder).Any())
				FolderOperations.TryDeleteFolder(folder);
		}

		return complete;
	}

	private static bool TryDelete(string file)
	{
		try
		{
			File.Delete(file);

			return true;
		}
		catch (DirectoryNotFoundException)
		{
			// The folder was never made: the file that the update meant to create is not there.
			return true;
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			s_logger.Error(exception, "The file \"" + file + "\" that the update made could not be deleted.");

			return false;
		}
	}
}
