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
	/// Adds a level to the document that the project file holds when the change has its turn: a level of that name, or of that folder, that was listed since the checks ran refuses
	/// the change, so that two creations of one name cannot both be listed.
	/// </summary>
	/// <exception cref="LevelOperationException">The document lists a level of that name or folder.</exception>
	public static ProjectDocument AddEntry(ProjectDocument document, string projectRoot, LevelEntry entry)
	{
		if (document.Levels.Any(level => string.Equals(level.Name, entry.Name, StringComparison.OrdinalIgnoreCase)))
			throw new LevelOperationException(LevelProblem.NameInUse, entry.Name, "The project has a level called " + entry.Name + " already.");

		if (IsListed(document, projectRoot, entry.Folder))
			throw new LevelOperationException(LevelProblem.AlreadyListed, StoredPath.Resolve(entry.Folder, projectRoot), "The project lists the level in " + StoredPath.Resolve(entry.Folder, projectRoot) + " already.");

		return document with { Levels = [.. document.Levels, entry] };
	}

	/// <summary>
	/// Tells whether a document lists a level folder.
	/// </summary>
	public static bool IsListed(ProjectDocument document, string projectRoot, string storedFolder)
		=> IndexOfFolder(document, projectRoot, StoredPath.Resolve(storedFolder, projectRoot)) >= 0;

	/// <summary>
	/// Finds the position of a level folder in the list of a document, or <c>-1</c>.
	/// </summary>
	public static int IndexOfFolder(ProjectDocument document, string projectRoot, string folder)
	{
		for (int index = 0; index < document.Levels.Count; index++)
		{
			if (string.Equals(StoredPath.Resolve(document.Levels[index].Folder, projectRoot), folder, StringComparison.OrdinalIgnoreCase))
				return index;
		}

		return -1;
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
