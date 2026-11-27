using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TombIDE.Core.Projects.Persistence;

namespace TombIDE.Core.ProjectSetup;

/// <summary>
/// Finds the folder that an import is about from the program that the user picked ("Import Project Using a .exe File..."), and the project files that the folder has already.
/// </summary>
public static class ImportFolderResolver
{
	/// <summary>
	/// Finds the project folder from the path of a game program. The program is the launcher in the project folder, or the engine in an <c>Engine</c> folder (at any depth, such as
	/// <c>Engine/Bin/x64</c>): then the project folder is the one that holds that <c>Engine</c> folder. A program that is in neither has its own folder as the project folder (the legacy
	/// project structure keeps the engine files in the project folder).
	/// </summary>
	/// <param name="executablePath">The path of the program.</param>
	/// <returns>The project folder.</returns>
	public static string ProjectFolderOf(string executablePath)
	{
		string folder = Path.GetDirectoryName(Path.GetFullPath(executablePath)) ?? string.Empty;

		for (string? current = folder; current is not null; current = Path.GetDirectoryName(current))
		{
			if (string.Equals(Path.GetFileName(current), ProjectFolderNames.Engine, StringComparison.OrdinalIgnoreCase) && Path.GetDirectoryName(current) is { } parent)
				return parent;
		}

		return folder;
	}

	/// <summary>
	/// Finds the project files that a folder has. A folder that has one is a project already (of the format of this version, or of the XML format of an older TombIDE that opening
	/// converts), and the import opens it.
	/// </summary>
	/// <param name="projectFolder">The project folder.</param>
	/// <returns>The project files in the folder itself, the file of the current format first, each with its format.</returns>
	public static IReadOnlyList<ExistingProjectFile> FindProjectFiles(string projectFolder)
	{
		if (!Directory.Exists(projectFolder))
			return [];

		var files = new List<ExistingProjectFile>();

		foreach (string file in FolderReader.GetFiles(projectFolder, "*" + TrprojFormat.Extension).Order(StringComparer.OrdinalIgnoreCase))
		{
			try
			{
				files.Add(new ExistingProjectFile(file, TrprojFormat.DetectFormat(File.ReadAllText(file))));
			}
			catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
			{
				// A file that cannot be read now is a project file all the same: the folder is a project and is opened (which says why the file cannot be read), never imported again.
				files.Add(new ExistingProjectFile(file, ProjectFileFormat.Json));
			}
		}

		return [.. files.OrderBy(static file => file.Format == ProjectFileFormat.Json ? 0 : 1)];
	}
}

/// <summary>
/// A project file that is in the folder of an import.
/// </summary>
/// <param name="Path">The full path of the file.</param>
/// <param name="Format">The format of the file: the current JSON format, or the XML format of TombIDE 1.x.</param>
public sealed record ExistingProjectFile(string Path, ProjectFileFormat Format);
