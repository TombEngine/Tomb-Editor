using Nickelony.Toolkit.LocalPaths;
using System;
using System.IO;

namespace TombLib.Scripting.State;

/// <summary>
/// Names the per-project state folder (<c>.tide</c> at the project root) and answers whether a path belongs to it.
/// </summary>
/// <remarks>
/// Every scan of a project (explorer, search, quick open, file watcher, builders' script folder copy, script file
/// lookups, archive service) uses this one check, so the folder is never listed, searched, copied or shipped.
/// Names compare through one <see cref="LocalPathComparisonPolicy"/>; the default is the policy of the current platform,
/// which ignores case on Windows. A folder named <c>.tide</c> is the state folder wherever it appears; a file such as
/// <c>.tide.txt</c> or a folder such as <c>.tidex</c> is not.
/// </remarks>
public static class ProjectStateFolder
{
	/// <summary>
	/// The name of the state folder.
	/// </summary>
	public const string Name = ".tide";

	private static readonly char[] s_separators = [Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar];

	/// <summary>
	/// Gets the path of the state folder of a project.
	/// </summary>
	/// <param name="projectRoot">The project root folder.</param>
	/// <returns>The path of the <c>.tide</c> folder inside <paramref name="projectRoot"/>.</returns>
	public static string GetPath(string projectRoot)
		=> Path.Combine(projectRoot, Name);

	/// <summary>
	/// Determines whether a single file or folder name is the state folder name.
	/// </summary>
	/// <param name="name">The name of a file or folder, without any directory part.</param>
	/// <param name="comparison">The path comparison policy; defaults to the policy of the current platform.</param>
	/// <returns><see langword="true"/> when <paramref name="name"/> is <c>.tide</c>; otherwise, <see langword="false"/>.</returns>
	public static bool IsStateFolderName(string name, LocalPathComparisonPolicy? comparison = null)
		=> string.Equals(name, Name, (comparison ?? LocalPathComparisonPolicy.ForCurrentPlatform).Comparison);

	/// <summary>
	/// Determines whether a path is the state folder or lies below a folder named like it.
	/// </summary>
	/// <param name="path">A relative or absolute path; both directory separators are accepted.</param>
	/// <param name="comparison">The path comparison policy; defaults to the policy of the current platform.</param>
	/// <returns><see langword="true"/> when any segment of <paramref name="path"/> is <c>.tide</c>; otherwise, <see langword="false"/>.</returns>
	public static bool IsStatePath(string path, LocalPathComparisonPolicy? comparison = null)
	{
		StringComparison stringComparison = (comparison ?? LocalPathComparisonPolicy.ForCurrentPlatform).Comparison;

		foreach (string segment in path.Split(s_separators, StringSplitOptions.RemoveEmptyEntries))
		{
			if (string.Equals(segment, Name, stringComparison))
				return true;
		}

		return false;
	}

	/// <summary>
	/// Determines whether a path is the state folder of a project or lies below it.
	/// </summary>
	/// <param name="path">The absolute path to test.</param>
	/// <param name="projectRoot">The absolute path of the project root folder.</param>
	/// <param name="comparison">The path comparison policy; defaults to the policy of the current platform.</param>
	/// <returns>
	/// <see langword="true"/> when <paramref name="path"/> is the <c>.tide</c> folder directly inside
	/// <paramref name="projectRoot"/> or below it; otherwise, <see langword="false"/>.
	/// </returns>
	public static bool IsStatePath(string path, string projectRoot, LocalPathComparisonPolicy? comparison = null)
	{
		LocalPathComparisonPolicy policy = comparison ?? LocalPathComparisonPolicy.ForCurrentPlatform;

		if (!LocalPath.TryNormalize(path, out string normalizedPath) || !LocalPath.TryNormalize(projectRoot, out string normalizedRoot))
			return false;

		if (!LocalPath.TryGetRelativePathWithSlashes(normalizedPath, normalizedRoot, policy, out string relativePath))
			return false;

		int separator = relativePath.IndexOf('/');
		string firstSegment = separator < 0 ? relativePath : relativePath[..separator];

		return IsStateFolderName(firstSegment, policy);
	}
}
