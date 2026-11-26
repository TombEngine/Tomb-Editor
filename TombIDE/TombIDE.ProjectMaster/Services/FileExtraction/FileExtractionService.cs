using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;

namespace TombIDE.ProjectMaster.Services.FileExtraction;

public sealed class FileExtractionService : IFileExtractionService
{
	public void ExtractEntries(IEnumerable<ZipArchiveEntry> entries, string targetDirectoryPath, bool overwrite = true, string? subPathToTrim = null,
		Action? entryProcessed = null)
	{
		// Resolve every target path first, so that an archive with an escaping entry extracts nothing at all: not even the target folder is created for it.
		var plannedEntries = new List<(ZipArchiveEntry Entry, string? TargetPath)>();

		foreach (ZipArchiveEntry entry in entries)
		{
			string relativePath = GetRelativePath(entry.FullName, subPathToTrim);

			plannedEntries.Add((entry, string.IsNullOrEmpty(relativePath) ? null : PlanEntry(entry, targetDirectoryPath, relativePath)));
		}

		Directory.CreateDirectory(targetDirectoryPath);

		foreach ((ZipArchiveEntry entry, string? targetPath) in plannedEntries)
		{
			if (targetPath is not null)
				ExtractEntry(entry, targetPath, overwrite);

			entryProcessed?.Invoke();
		}
	}

	/// <summary>
	/// Combines a target directory with an archive-relative path and makes sure the result stays inside the target directory.
	/// </summary>
	/// <param name="targetDirectoryPath">The directory that everything must stay inside.</param>
	/// <param name="relativePath">The archive-relative path of an entry.</param>
	/// <returns>The full path of the entry inside the target directory.</returns>
	/// <exception cref="InvalidDataException">
	/// The path is rooted (<c>\abs</c>, <c>C:rel</c>, <c>C:\abs</c>, <c>\\server\share\x</c>), or climbs out of the target directory.
	/// </exception>
	public static string ResolveConfinedPath(string targetDirectoryPath, string relativePath)
	{
		string target = Path.GetFullPath(targetDirectoryPath);

		// A rooted path replaces the target in Path.Combine. Even one that would land inside the target is not an archive-relative path, and "\abs" and "C:rel" are inside a
		// target that is the root of a drive, so no rooted entry is accepted.
		if (Path.IsPathRooted(relativePath))
			throw new InvalidDataException("The archive entry \"" + relativePath + "\" has a rooted path and would be extracted outside of \"" + target + "\".");

		string fullPath = Path.GetFullPath(Path.Combine(target, relativePath));

		if (!IsTargetOrInside(fullPath, target))
			throw new InvalidDataException("The archive entry \"" + relativePath + "\" would be extracted outside of \"" + target + "\".");

		return fullPath;
	}

	// The root of a drive or a share (C:\, \\server\share\) ends in a separator, so the prefix of the paths inside it is the root itself, not the root and one more separator.
	private static bool IsTargetOrInside(string fullPath, string target)
	{
		string comparablePath = Path.TrimEndingDirectorySeparator(fullPath);
		string comparableTarget = Path.TrimEndingDirectorySeparator(target);
		string prefix = Path.EndsInDirectorySeparator(comparableTarget) ? comparableTarget : comparableTarget + Path.DirectorySeparatorChar;

		return comparablePath.Equals(comparableTarget, StringComparison.OrdinalIgnoreCase) || comparablePath.StartsWith(prefix, StringComparison.OrdinalIgnoreCase);
	}

	// A directory entry can be the target folder itself ("./"); a file entry cannot (it would replace the folder), and it is rejected before anything is written.
	private static string PlanEntry(ZipArchiveEntry entry, string targetDirectoryPath, string relativePath)
	{
		string fullPath = ResolveConfinedPath(targetDirectoryPath, relativePath);
		string target = Path.TrimEndingDirectorySeparator(Path.GetFullPath(targetDirectoryPath));

		if (!IsDirectoryEntry(entry) && Path.TrimEndingDirectorySeparator(fullPath).Equals(target, StringComparison.OrdinalIgnoreCase))
			throw new InvalidDataException("The archive entry \"" + relativePath + "\" is a file that would replace the target folder \"" + target + "\".");

		return fullPath;
	}

	private static bool IsDirectoryEntry(ZipArchiveEntry entry)
		=> entry.FullName.EndsWith('/') || entry.FullName.EndsWith('\\');

	private static void ExtractEntry(ZipArchiveEntry entry, string targetPath, bool overwrite)
	{
		if (IsDirectoryEntry(entry))
		{
			Directory.CreateDirectory(targetPath);
			return;
		}

		// Ensure the file's parent directory exists
		string? fileDirectory = Path.GetDirectoryName(targetPath);

		if (!string.IsNullOrEmpty(fileDirectory))
			Directory.CreateDirectory(fileDirectory);

		if (overwrite || !File.Exists(targetPath))
			entry.ExtractToFile(targetPath, overwrite);
	}

	public void CopyFilesToDirectory(IEnumerable<FileInfo> files, string targetDirectoryPath, bool overwrite = true, string? subPathToTrim = null)
	{
		Directory.CreateDirectory(targetDirectoryPath);

		foreach (FileInfo file in files)
		{
			string relativePath = GetRelativePath(file.FullName, subPathToTrim);

			if (string.IsNullOrEmpty(relativePath))
				continue;

			string targetPath = Path.Combine(targetDirectoryPath, relativePath);

			// Ensure the file's parent directory exists
			string? fileDirectory = Path.GetDirectoryName(targetPath);

			if (!string.IsNullOrEmpty(fileDirectory))
				Directory.CreateDirectory(fileDirectory);

			file.CopyTo(targetPath, overwrite);
		}
	}

	/// <summary>
	/// Gets the relative path by trimming the specified sub-path from the full path.
	/// </summary>
	/// <param name="fullPath">The full path to process.</param>
	/// <param name="subPathToTrim">The sub-path to trim from the full path.</param>
	/// <returns>
	/// The relative path after trimming the sub-path.
	/// <para>For example, <c>"Engine/bin/x64/TombEngine.exe"</c> with sub-path <c>"Engine/bin/"</c> becomes <c>"x64/TombEngine.exe"</c>.</para>
	/// </returns>
	private static string GetRelativePath(string fullPath, string? subPathToTrim)
	{
		if (string.IsNullOrEmpty(subPathToTrim))
			return fullPath;

		if (fullPath.StartsWith(subPathToTrim, StringComparison.OrdinalIgnoreCase))
			return fullPath[subPathToTrim.Length..];

		// Fallback: return just the file name if the sub-path doesn't match
		return Path.GetFileName(fullPath);
	}
}
