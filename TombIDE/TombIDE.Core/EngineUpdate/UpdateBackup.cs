using Nickelony.Toolkit.AtomicFiles;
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
	private static readonly AtomicFileWriter s_writer = new();

	private const int MaxNameAttempts = 100;

	/// <summary>
	/// Copies the files that the update replaces into a new backup folder. The files are copied into a folder of this backup alone, which gets its name only when the copy is complete,
	/// so that a backup that is there (of another update in the same second, in this session or in another one) is never written into or deleted. A backup that cannot be completed is
	/// deleted again.
	/// </summary>
	/// <param name="workset">What the update touches.</param>
	/// <param name="parentFolder">The folder that holds the backups of the project.</param>
	/// <param name="name">The name of this backup; <c> (2)</c>, <c> (3)</c> and so on are added when a backup of that name is there.</param>
	/// <param name="onFileCopied">Called after every file, with the number of files that are done.</param>
	/// <param name="cancellationToken">A token that stops the copy; the partial backup is deleted.</param>
	/// <returns>The backup folder.</returns>
	public static string Create(UpdateWorkset workset, string parentFolder, string name, Action<int> onFileCopied, CancellationToken cancellationToken)
	{
		string staging = Path.Combine(parentFolder, ".incomplete " + Guid.NewGuid().ToString("N"));

		_ = Directory.CreateDirectory(staging);

		try
		{
			int done = 0;

			foreach (string file in workset.BackupFiles)
			{
				cancellationToken.ThrowIfCancellationRequested();

				string target = Path.Combine(staging, Path.GetRelativePath(workset.Root, file));

				_ = Directory.CreateDirectory(Path.GetDirectoryName(target) ?? staging);
				File.Copy(file, target, overwrite: false);
				onFileCopied(++done);
			}

			return Publish(staging, parentFolder, name);
		}
		catch
		{
			Delete(staging);

			throw;
		}
	}

	// Directory.Move fails when the target is there, so the first free name is taken with no moment in which two backups could pick the same one.
	private static string Publish(string staging, string parentFolder, string name)
	{
		for (int number = 1; number <= MaxNameAttempts; number++)
		{
			string folder = Path.Combine(parentFolder, number == 1 ? name : name + " (" + number + ")");

			if (Directory.Exists(folder) || File.Exists(folder))
				continue;

			try
			{
				Directory.Move(staging, folder);

				return folder;
			}
			catch (IOException) when (Directory.Exists(folder) || File.Exists(folder))
			{
				// Another backup took the name in the meantime.
			}
		}

		throw new IOException("No free name for the backup " + name + " in " + parentFolder + ".");
	}

	/// <summary>
	/// Deletes a backup folder, and the folder that holds the backups of the project when it is empty then.
	/// </summary>
	/// <param name="backupFolder">The backup folder.</param>
	public static void Delete(string backupFolder)
	{
		FolderOperations.TryDeleteFolder(backupFolder);

		string? parent = Path.GetDirectoryName(backupFolder);

		// Only an empty folder is removed: the backup of another update may be made in it at the same time.
		try
		{
			if (parent is not null && Directory.Exists(parent) && !Directory.EnumerateFileSystemEntries(parent).Any())
				Directory.Delete(parent, recursive: false);
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			s_logger.Warn(exception, "The folder of the update backups \"" + parent + "\" could not be removed.");
		}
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
			complete &= FolderOperations.TryDeleteFile(file, s_logger);

		foreach (string file in workset.BackupFiles)
		{
			string source = Path.Combine(backupFolder, Path.GetRelativePath(workset.Root, file));

			try
			{
				_ = Directory.CreateDirectory(Path.GetDirectoryName(file) ?? workset.Root);
				CopyOver(source, file);
			}
			catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
			{
				s_logger.Error(exception, "The file \"" + file + "\" could not be restored from the backup.");
				complete = false;
			}
		}

		foreach (string folder in workset.CreatedFolders)
		{
			try
			{
				if (Directory.Exists(folder) && !Directory.EnumerateFileSystemEntries(folder).Any())
					Directory.Delete(folder);
			}
			catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
			{
				// A folder that the update made and that cannot be removed is left; the files are what the restore is about.
				s_logger.Warn(exception, "The folder \"" + folder + "\" that the update made could not be removed.");
			}
		}

		return complete;
	}

	// The copy is made beside the file and published whole by the atomic writer, which replaces a hidden or system file as well (File.Copy cannot) and never leaves half a file. The file keeps
	// the time of the last change of its backup, as File.Copy kept it. The callers run on worker threads, so waiting for the write blocks no user interface.
	private static void CopyOver(string source, string file)
	{
		AtomicWriteResult result = s_writer.WriteStreamAsync(
			file,
			async (destination, token) =>
			{
				await using var input = new FileStream(source, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, useAsync: true);

				await input.CopyToAsync(destination, token).ConfigureAwait(false);
			},
			new AtomicWriteOptions { LastWriteTimeUtc = File.GetLastWriteTimeUtc(source) }).GetAwaiter().GetResult();

		result.ThrowIfNotWritten(file);
	}
}
