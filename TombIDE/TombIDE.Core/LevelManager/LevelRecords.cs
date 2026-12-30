using System;
using System.IO;
using System.Linq;
using TombIDE.Core.Projects;

namespace TombIDE.Core.LevelManager;

/// <summary>
/// What the services that add a level to a project share: the checks of the names, and the level as the project lists it.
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
	/// Makes the level as the project lists it, from its entry.
	/// </summary>
	public static ProjectLevel ToLevel(Project project, LevelEntry entry)
	{
		string folder = StoredPath.Resolve(entry.Folder, project.Root);

		return new ProjectLevel(entry.Name, folder, entry.StartupFile, project.IsExternal(folder));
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
	/// Finds the position of a level in the list of a document, or <c>-1</c>. Two levels can be in one folder, so a level is known by its folder and its name together: another level of the folder is
	/// never taken for one that left the list.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <param name="projectRoot">The project folder.</param>
	/// <param name="folder">The folder of the level.</param>
	/// <param name="name">The name of the level, or <see langword="null"/> for the first level of the folder.</param>
	public static int IndexOfFolder(ProjectDocument document, string projectRoot, string folder, string? name = null)
	{
		for (int index = 0; index < document.Levels.Count; index++)
		{
			if (string.Equals(StoredPath.Resolve(document.Levels[index].Folder, projectRoot), folder, StringComparison.OrdinalIgnoreCase) && (name is null || document.Levels[index].Name == name))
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
		int index = IndexOfFolder(project.Document, project.Root, level.Directory, level.Name);

		return index >= 0 ? index : throw new LevelOperationException(LevelProblem.NotListed, level.Directory, "The project does not list the level in " + level.Directory + ".");
	}
}
