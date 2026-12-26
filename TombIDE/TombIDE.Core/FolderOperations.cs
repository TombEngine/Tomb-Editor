using Nickelony.Toolkit.FileOperations;
using NLog;
using System;
using System.IO;
using System.Linq;

namespace TombIDE.Core;

/// <summary>
/// The small file system operations that the services of the IDE share.
/// </summary>
internal static class FolderOperations
{
	/// <summary>
	/// Tells whether a folder is not there or has nothing in it.
	/// </summary>
	public static bool IsMissingOrEmpty(string folder)
		=> !Directory.Exists(folder) || !Directory.EnumerateFileSystemEntries(folder).Any();

	/// <summary>
	/// Moves everything in a folder into another folder, and deletes the first folder. A file of the same name in the destination is replaced. It also works across drives.
	/// </summary>
	/// <param name="source">The folder to empty.</param>
	/// <param name="destination">The folder that receives the content. It is created when it is not there.</param>
	public static void MoveContents(string source, string destination)
	{
		_ = Directory.CreateDirectory(destination);

		foreach (string directory in Directory.EnumerateDirectories(source))
			MoveContents(directory, Path.Combine(destination, Path.GetFileName(directory)));

		foreach (string file in Directory.EnumerateFiles(source))
			File.Move(file, Path.Combine(destination, Path.GetFileName(file)), overwrite: true);

		Directory.Delete(source, recursive: false);
	}

	/// <summary>
	/// Renames or moves a folder. A move to a name that differs in case only goes through a name in between, which the file system needs; when the second step fails, the folder goes back
	/// to its old name.
	/// </summary>
	/// <param name="oldFolder">The folder.</param>
	/// <param name="newFolder">The new place, which is not there (or is the same folder with another spelling of case).</param>
	/// <exception cref="IOException">The folder cannot be moved, for example because a file in it is in use.</exception>
	/// <exception cref="UnauthorizedAccessException">The folder cannot be moved: access is denied.</exception>
	public static void MoveFolder(string oldFolder, string newFolder)
	{
		if (!string.Equals(oldFolder, newFolder, StringComparison.OrdinalIgnoreCase))
		{
			Directory.Move(oldFolder, newFolder);

			return;
		}

		string temporary = newFolder + "_TEMP" + Guid.NewGuid().ToString("N")[..6];

		Directory.Move(oldFolder, temporary);

		try
		{
			Directory.Move(temporary, newFolder);
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			TryMoveBack(temporary, oldFolder);

			throw;
		}
	}

	/// <summary>
	/// Moves a folder back to the place it came from after a later step failed; it stays where it is when that fails too.
	/// </summary>
	/// <param name="movedFolder">Where the folder is now.</param>
	/// <param name="originalFolder">Where it came from.</param>
	public static void TryMoveBack(string movedFolder, string originalFolder)
	{
		try
		{
			Directory.Move(movedFolder, originalFolder);
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			// The folder stays where it is; what was changed with it still works under the new name.
		}
	}

	/// <summary>
	/// Deletes everything in a folder and keeps the folder, hidden and system items and read-only files included (the library clears the read-only attribute of what refused the delete, as a
	/// file manager does). A file or folder that cannot be deleted stays; the work of cleaning up after a failure goes on with the rest. It is meant for the folder that the IDE has just
	/// filled itself, to take back what it put there.
	/// </summary>
	public static void TryDeleteContents(string folder)
	{
		if (!Directory.Exists(folder))
			return;

		var options = new EnumerationOptions { AttributesToSkip = 0 };

		try
		{
			foreach (string file in Directory.EnumerateFiles(folder, "*", options))
			{
				try
				{
					LocalWritableFileTreeFileSystem.Instance.Delete(file, onlyIfEmpty: false);
				}
				catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
				{
					// The file stays; the rest is deleted.
				}
			}

			foreach (string directory in Directory.EnumerateDirectories(folder, "*", options))
				TryDeleteFolder(directory);
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			// The folder cannot be listed; there is nothing more that can be done for it.
		}
	}

	/// <summary>
	/// Deletes a folder with everything in it; it stays when it cannot be deleted. The library clears the read-only attribute of what refused the delete, as a file manager does, and a link
	/// below the folder is removed itself and never followed. A delete that fails midway can leave the items that survive with the read-only attribute cleared.
	/// </summary>
	/// <param name="folder">The folder.</param>
	/// <param name="logger">Where a folder that stays is noted, or <see langword="null"/> for nowhere.</param>
	public static void TryDeleteFolder(string folder, Logger? logger = null)
	{
		try
		{
			if (Directory.Exists(folder))
				LocalWritableFileTreeFileSystem.Instance.Delete(folder, onlyIfEmpty: false);
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			// A cleanup that cannot finish leaves what it could not delete.
			logger?.Warn(exception, "The folder {0} could not be deleted.", folder);
		}
	}

	/// <summary>
	/// Deletes a file; it stays when it cannot be deleted.
	/// </summary>
	/// <param name="file">The file.</param>
	/// <param name="logger">Where a file that stays is noted, or <see langword="null"/> for nowhere.</param>
	/// <returns><see langword="true"/> when the file is not there any more (a file whose folder is not there is not there); <see langword="false"/> when it stays.</returns>
	public static bool TryDeleteFile(string file, Logger? logger = null)
	{
		try
		{
			File.Delete(file);

			return true;
		}
		catch (DirectoryNotFoundException)
		{
			return true;
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			// A cleanup that cannot finish leaves what it could not delete.
			logger?.Warn(exception, "The file {0} could not be deleted.", file);

			return false;
		}
	}
}
