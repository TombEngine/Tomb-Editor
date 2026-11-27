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
	/// Deletes everything in a folder and keeps the folder. A file or folder that cannot be deleted stays; the work of cleaning up after a failure goes on with the rest.
	/// </summary>
	public static void TryDeleteContents(string folder)
	{
		if (!Directory.Exists(folder))
			return;

		try
		{
			foreach (string file in Directory.EnumerateFiles(folder))
				TryDeleteFile(file);

			foreach (string directory in Directory.EnumerateDirectories(folder))
				TryDeleteFolder(directory);
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			// The folder cannot be listed; there is nothing more that can be done for it.
		}
	}

	/// <summary>
	/// Deletes a folder with everything in it; it stays when it cannot be deleted.
	/// </summary>
	public static void TryDeleteFolder(string folder)
	{
		try
		{
			if (Directory.Exists(folder))
				Directory.Delete(folder, recursive: true);
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			// A cleanup that cannot finish leaves what it could not delete.
		}
	}

	/// <summary>
	/// Deletes a file; it stays when it cannot be deleted.
	/// </summary>
	public static void TryDeleteFile(string file)
	{
		try
		{
			File.Delete(file);
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			// A cleanup that cannot finish leaves what it could not delete.
		}
	}
}
