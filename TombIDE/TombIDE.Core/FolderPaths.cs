using Nickelony.Toolkit.LocalPaths;
using System;
using System.IO;

namespace TombIDE.Core;

/// <summary>
/// The rule of the IDE for telling paths apart: a path is made full (a relative one is relative to the current folder), without a trailing separator, and two paths are the same, or one is
/// inside the other, without regard to case (<see cref="LocalPathComparisonPolicy.CaseInsensitive"/>, the rule of Windows file systems). The work is done by <see cref="LocalPath"/> of the
/// Toolkit; this class holds the policy so that no service spells it out again.
/// </summary>
public static class FolderPaths
{
	/// <summary>
	/// Makes a path full and without a trailing separator, so that two spellings of one folder are equal strings.
	/// </summary>
	/// <param name="path">The path; a relative one is resolved against the current folder.</param>
	/// <returns>The full path, without a trailing separator (the root of a drive keeps its own).</returns>
	/// <exception cref="ArgumentException">The path is empty.</exception>
	/// <exception cref="NotSupportedException">The path names a device, or has a colon that is not part of the drive.</exception>
	public static string Normalize(string path)
		=> LocalPath.Normalize(Path.GetFullPath(path));

	/// <summary>
	/// Tells whether two paths are the same file or folder, without regard to case, to a trailing separator or to the way the path is spelled (<c>..</c>, <c>/</c>).
	/// </summary>
	/// <param name="left">The first path.</param>
	/// <param name="right">The second path.</param>
	/// <returns><see langword="true"/> when they are the same; two strings that are not paths are the same when they are equal without regard to case.</returns>
	public static bool IsSame(string left, string right)
	{
		try
		{
			return string.Equals(Normalize(left), Normalize(right), LocalPathComparisonPolicy.CaseInsensitive.Comparison);
		}
		catch (Exception exception) when (exception is ArgumentException or NotSupportedException or IOException)
		{
			return string.Equals(left, right, StringComparison.OrdinalIgnoreCase);
		}
	}

	/// <summary>
	/// Tells whether a path is a folder or inside it.
	/// </summary>
	/// <param name="path">The path.</param>
	/// <param name="folder">The folder.</param>
	/// <returns>
	/// <see langword="true"/> when <paramref name="path"/> is <paramref name="folder"/> or below it; a sibling that starts with the same letters is not inside, and the root of a drive holds
	/// everything on it. A string that is not a path (empty, a device, a colon after the drive) is inside nothing and holds nothing, so a guard that asks never throws.
	/// </returns>
	public static bool IsSameOrInside(string path, string folder)
	{
		try
		{
			return LocalPath.IsFolderOrDescendant(Normalize(path), Normalize(folder), LocalPathComparisonPolicy.CaseInsensitive);
		}
		catch (Exception exception) when (exception is ArgumentException or NotSupportedException or IOException)
		{
			return false;
		}
	}
}
