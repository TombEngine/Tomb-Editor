using Nickelony.Toolkit.LocalPaths;
using System;
using System.IO;

namespace TombLib.Scripting.State;

/// <summary>
/// Names the per-project state folder (<c>.tide</c> at the project root) and answers whether a path belongs to it.
/// </summary>
/// <remarks>
/// <para>
/// Every scan of a project (explorer, search, quick open, file watcher, the script folder copy of the builders, script
/// file lookups, archive service) uses this one rule, so the folder is never listed, searched, copied or shipped.
/// </para>
/// <para>
/// The rule is the same everywhere: a path below the project root is excluded when any of its segments is
/// <c>.tide</c>, so a nested <c>Scripts\.tide</c> is excluded as well. Names compare ordinally and ignore case on every
/// platform, because the folder travels in archives between platforms. A file such as <c>.tide.txt</c> or a folder
/// such as <c>.tidex</c> is not excluded. Only the part of a path below the project root counts, so a project that is
/// itself stored in a folder named <c>.tide</c> keeps all of its files.
/// </para>
/// </remarks>
public static class ProjectStateFolder
{
	/// <summary>
	/// The name of the state folder.
	/// </summary>
	public const string Name = ".tide";

	/// <summary>
	/// The name of the subfolder of the state folder that holds the machine-local state (<c>.tide\state</c>), which is not shared with the project.
	/// </summary>
	public const string StateFolderName = "state";

	/// <summary>
	/// The content of <c>.tide\.gitignore</c>: the machine-local state is not shared, the settings are.
	/// </summary>
	public const string IgnoreFileContent = "/state/\n";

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
	/// <returns><see langword="true"/> when <paramref name="name"/> is <c>.tide</c>, ignoring case; otherwise, <see langword="false"/>.</returns>
	public static bool IsName(string name)
		=> string.Equals(name, Name, StringComparison.OrdinalIgnoreCase);

	/// <summary>
	/// Determines whether a path below the project root is excluded because it is, or lies below, a folder named <c>.tide</c>.
	/// </summary>
	/// <param name="relativePath">The path relative to the project root; both directory separators are accepted.</param>
	/// <returns>
	/// <see langword="true"/> when any segment of <paramref name="relativePath"/> is <c>.tide</c>; otherwise, <see langword="false"/>.
	/// </returns>
	/// <exception cref="ArgumentException"><paramref name="relativePath"/> is rooted; the folders above the project root never count.</exception>
	public static bool IsExcludedRelativePath(string relativePath)
	{
		if (Path.IsPathRooted(relativePath))
			throw new ArgumentException("The path must be relative to the project root.", nameof(relativePath));

		foreach (string segment in relativePath.Split(s_separators, StringSplitOptions.RemoveEmptyEntries))
		{
			if (IsName(segment))
				return true;
		}

		return false;
	}

	/// <summary>
	/// Determines whether an absolute path lies in the state folder of a project, applying the rule of
	/// <see cref="IsExcludedRelativePath"/> to the part of the path below the project root.
	/// </summary>
	/// <param name="path">The absolute path to test.</param>
	/// <param name="projectRoot">The absolute path of the project root folder.</param>
	/// <returns>
	/// <see langword="true"/> when <paramref name="path"/> lies below <paramref name="projectRoot"/> and a segment of the part
	/// below the root is <c>.tide</c>; <see langword="false"/> for the root itself, for a path outside the root, and for a path
	/// that is not fully qualified.
	/// </returns>
	public static bool IsInStateFolder(string path, string projectRoot)
	{
		if (!LocalPath.TryNormalize(path, out string normalizedPath) || !LocalPath.TryNormalize(projectRoot, out string normalizedRoot))
			return false;

		LocalPathComparisonPolicy comparison = LocalPathComparisonPolicy.CaseInsensitive;

		return LocalPath.TryGetRelativePathWithSlashes(normalizedPath, normalizedRoot, comparison, out string relativePath)
			&& IsExcludedRelativePath(relativePath);
	}
}
