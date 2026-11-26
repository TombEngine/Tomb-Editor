using System;
using System.IO;

namespace TombIDE.Core.Projects;

/// <summary>
/// The form in which a project file stores a path: relative to the project folder when the path is inside it, and absolute when it is not (a level in another place), in
/// both cases with forward slashes so that the file reads the same everywhere.
/// </summary>
public static class StoredPath
{
	/// <summary>
	/// Turns a path into its stored form.
	/// </summary>
	/// <param name="path">The absolute path.</param>
	/// <param name="projectRoot">The project folder.</param>
	/// <returns>The path relative to <paramref name="projectRoot"/> when it is inside it (<c>.</c> for the folder itself); otherwise the absolute path.</returns>
	public static string From(string path, string projectRoot)
	{
		string full = Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
		string relative = Path.GetRelativePath(Path.GetFullPath(projectRoot), full);

		bool isInside = !Path.IsPathRooted(relative) && relative != ".." && !relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal);

		return (isInside ? relative : full).Replace('\\', '/');
	}

	/// <summary>
	/// Turns a stored path into an absolute path.
	/// </summary>
	/// <param name="stored">The stored path.</param>
	/// <param name="projectRoot">The project folder.</param>
	/// <returns>The absolute path, with the separators of the platform.</returns>
	public static string Resolve(string stored, string projectRoot)
		=> Path.TrimEndingDirectorySeparator(Path.GetFullPath(stored, Path.GetFullPath(projectRoot)));

	/// <summary>
	/// Whether a stored path is relative to the project folder.
	/// </summary>
	public static bool IsRelative(string stored)
		=> !Path.IsPathRooted(stored);
}
