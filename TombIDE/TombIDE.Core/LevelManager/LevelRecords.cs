using System;
using System.IO;
using System.Linq;
using TombIDE.Core.Projects;

namespace TombIDE.Core.LevelManager;

/// <summary>
/// What the services that add a level to a project share: the checks of the names, the level file of a folder, and the level as the project lists it.
/// </summary>
internal static class LevelRecords
{
	/// <summary>
	/// Checks the name of a level and of its data file.
	/// </summary>
	/// <exception cref="LevelOperationException">A name is empty after its cleaning, is not plain English text, or the project has a level of the name.</exception>
	public static (string Name, string DataFileName) RequireNames(Project project, string name, string dataFileName)
	{
		string levelName = LevelNames.ValidateName(name)
			?? throw new LevelOperationException(LevelProblem.InvalidName, name, "The level name is empty.");

		if (!LevelNames.IsPlainText(levelName))
			throw new LevelOperationException(LevelProblem.NameNotPlainText, levelName, "The level name has characters that are not plain English text.");

		string dataFile = LevelNames.ValidateDataFileName(dataFileName)
			?? throw new LevelOperationException(LevelProblem.InvalidDataFileName, dataFileName, "The data file name is empty.");

		if (!LevelNames.IsPlainText(dataFile))
			throw new LevelOperationException(LevelProblem.DataFileNameNotPlainText, dataFile, "The data file name has characters that are not plain English text.");

		if (project.Document.Levels.Any(level => string.Equals(level.Name, levelName, StringComparison.OrdinalIgnoreCase)))
			throw new LevelOperationException(LevelProblem.NameInUse, levelName, "The project has a level called " + levelName + " already.");

		return (levelName, dataFile);
	}

	/// <summary>
	/// Writes the level file of a level folder: the file that is there, or <c>project.trlvl</c>. A folder with several level files is left as it is, because it cannot be told
	/// which of them is the one of the level.
	/// </summary>
	public static void WriteLevelFile(string folder, string name, string? startupFile)
	{
		string[] files = FolderReader.GetFiles(folder, "*.trlvl");

		if (files.Length > 1)
			return;

		LevelFile.Write(files.Length == 1 ? files[0] : Path.Combine(folder, LevelFile.DefaultFileName), name, startupFile);
	}

	/// <summary>
	/// Makes the level as the project lists it, from its entry.
	/// </summary>
	public static ProjectLevel ToLevel(Project project, LevelEntry entry)
	{
		string folder = StoredPath.Resolve(entry.Folder, project.Root);

		return new ProjectLevel(entry.Name, folder, entry.StartupFile, IsListed: true, IsExternal: project.IsExternal(folder));
	}

	/// <summary>
	/// Finds the position of a level in the list of the project file.
	/// </summary>
	/// <exception cref="LevelOperationException">The project file does not list the level.</exception>
	public static int IndexOf(Project project, ProjectLevel level)
	{
		for (int index = 0; index < project.Document.Levels.Count; index++)
		{
			if (string.Equals(StoredPath.Resolve(project.Document.Levels[index].Folder, project.Root), level.Directory, StringComparison.OrdinalIgnoreCase))
				return index;
		}

		throw new LevelOperationException(LevelProblem.NotListed, level.Directory, "The project does not list the level in " + level.Directory + ".");
	}
}
