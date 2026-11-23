using System;
using System.IO;

namespace TombIDE.ScriptingStudio.Agent;

/// <summary>
/// Tells where a path really leads once symbolic links and junctions are followed (plan phase 10; phase 9 review finding 8).
/// </summary>
/// <remarks>
/// <para>
/// The editor commands of the library compare the text of a path with the roots of the workspace and follow no link, so a junction or a symbolic link inside the script folder
/// (a shared project can carry one) would give an agent a way to a file outside it. The hooks of the studio ask this guard about the final target before they read or open a file.
/// </para>
/// </remarks>
internal static class LinkGuard
{
	/// <summary>
	/// Tells whether the final target of a path is the folder or below it. The folder is resolved too, so a script folder that is itself a link is fine.
	/// </summary>
	/// <param name="folder">The folder.</param>
	/// <param name="path">The path to a file or a folder, which may not exist.</param>
	/// <returns><see langword="true"/> when the path leads to the folder or below it.</returns>
	public static bool IsInside(string folder, string path)
	{
		string root = Path.TrimEndingDirectorySeparator(ResolveFinalPath(folder));
		string target = Path.TrimEndingDirectorySeparator(ResolveFinalPath(path));

		return target.Equals(root, StringComparison.OrdinalIgnoreCase) || target.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
	}

	/// <summary>
	/// Gets the full path that a path leads to when every link on the way is followed, from the first folder down. A part that does not exist ends the following: what is below
	/// it cannot be a link.
	/// </summary>
	/// <param name="path">The path.</param>
	/// <returns>The full path of the final target.</returns>
	public static string ResolveFinalPath(string path)
	{
		string full = Path.GetFullPath(path);
		string current = Path.GetPathRoot(full) ?? string.Empty;
		string[] parts = full[current.Length..].Split(Path.DirectorySeparatorChar, StringSplitOptions.RemoveEmptyEntries);

		for (int i = 0; i < parts.Length; i++)
		{
			current = Path.Combine(current, parts[i]);

			FileSystemInfo info = Directory.Exists(current) ? new DirectoryInfo(current) : new FileInfo(current);

			if (!info.Exists)
			{
				current = Path.Combine([current, .. parts[(i + 1)..]]);

				break;
			}

			if (info.LinkTarget is null)
				continue;

			try
			{
				if (info.ResolveLinkTarget(returnFinalTarget: true) is { } target)
					current = target.FullName;
			}
			catch (IOException)
			{
				// A link that cannot be followed (a loop, a target that is gone) leads nowhere that is inside, so no folder contains the answer.
				return "?";
			}
		}

		return current;
	}
}
