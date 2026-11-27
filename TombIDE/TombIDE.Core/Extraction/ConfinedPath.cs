using System;
using System.IO;

namespace TombIDE.Core.Extraction;

/// <summary>
/// Resolves the path of an archive entry inside a target folder and refuses every path that would leave it. This is the one rule of the IDE for unpacking an archive:
/// an entry is written below the target folder, whatever its name says.
/// </summary>
public static class ConfinedPath
{
	/// <summary>
	/// Combines a target folder with an archive-relative path and makes sure that the result stays inside the target folder.
	/// </summary>
	/// <param name="targetDirectory">The folder that everything must stay inside.</param>
	/// <param name="relativePath">The archive-relative path of an entry.</param>
	/// <returns>The full path of the entry inside the target folder.</returns>
	/// <exception cref="InvalidDataException">
	/// The path is rooted (<c>\abs</c>, <c>C:rel</c>, <c>C:\abs</c>, <c>\\server\share\x</c>), names a stream of a file (<c>file.txt:stream</c>), or climbs out of the target folder.
	/// </exception>
	public static string Resolve(string targetDirectory, string relativePath)
	{
		string target = Path.GetFullPath(targetDirectory);

		// A rooted path replaces the target in Path.Combine. Even one that would land inside the target is not an archive-relative path, and "\abs" and "C:rel" are inside a
		// target that is the root of a drive, so no rooted entry is accepted.
		if (Path.IsPathRooted(relativePath))
			throw new InvalidDataException("The archive entry \"" + relativePath + "\" has a rooted path and would be extracted outside of \"" + target + "\".");

		// A colon in a file name makes an alternate data stream of the file in front of it, which a listing of the folder does not show.
		if (relativePath.Contains(':', StringComparison.Ordinal))
			throw new InvalidDataException("The archive entry \"" + relativePath + "\" has a colon in its path, which is not a part of a file name.");

		string fullPath = Path.GetFullPath(Path.Combine(target, relativePath));

		if (!FolderPaths.IsSameOrInside(fullPath, target))
			throw new InvalidDataException("The archive entry \"" + relativePath + "\" would be extracted outside of \"" + target + "\".");

		return fullPath;
	}
}
