using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace TombIDE.Core.Projects;

/// <summary>
/// Helps the user to find a project again that was moved: where to start looking, and which project file is in the folder that the user picked.
/// </summary>
public static class ProjectRelocation
{
	/// <summary>
	/// Finds the nearest folder that exists: the folder itself, or the first of its parents that is there.
	/// </summary>
	/// <param name="path">The path of a folder that may be gone.</param>
	/// <returns>The folder, or <see langword="null"/> when not even the drive is there.</returns>
	public static string? FindNearestExistingFolder(string path)
	{
		string? current = Path.GetFullPath(path);

		while (current is not null && !Directory.Exists(current))
			current = Path.GetDirectoryName(current);

		return current;
	}

	/// <summary>
	/// Finds the project file of a project that was moved, in the folder that the user picked: the file that has the name of the old one, or else the only project file that the
	/// folder has.
	/// </summary>
	/// <param name="previousProjectFile">The path that the project file had.</param>
	/// <param name="folder">The folder that the user picked.</param>
	/// <returns>The project file, and the project files of the folder when there is none that can be told (none, or several without the name of the old one).</returns>
	public static ProjectLocation Locate(string previousProjectFile, string folder)
	{
		string[] files = [.. FolderReader.GetFiles(folder, "*.trproj").Order(StringComparer.OrdinalIgnoreCase)];
		string name = Path.GetFileName(previousProjectFile);

		if (files.FirstOrDefault(file => string.Equals(Path.GetFileName(file), name, StringComparison.OrdinalIgnoreCase)) is { } sameName)
			return new ProjectLocation(sameName, files);

		return new ProjectLocation(files.Length == 1 ? files[0] : null, files);
	}
}

/// <summary>
/// The project file that was found in a folder.
/// </summary>
/// <param name="ProjectFile">The project file, or <see langword="null"/> when none could be picked.</param>
/// <param name="Candidates">The project files of the folder.</param>
public sealed record ProjectLocation(string? ProjectFile, IReadOnlyList<string> Candidates);
