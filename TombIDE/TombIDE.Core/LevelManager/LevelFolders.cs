using System.IO;
using TombIDE.Core.Projects;

namespace TombIDE.Core.LevelManager;

/// <summary>
/// Where the levels that a project makes or copies live: a folder named after the level, in the levels folder.
/// </summary>
public static class LevelFolders
{
	/// <summary>
	/// Gets the folder that a new or copied level gets.
	/// </summary>
	/// <param name="project">The project.</param>
	/// <param name="levelName">The cleaned name of the level.</param>
	/// <returns>The path of the folder.</returns>
	public static string GetFolder(Project project, string levelName)
		=> Path.Combine(project.LevelsDirectory, levelName);

	/// <summary>
	/// Tells whether a level can be made in a folder: the folder is not there yet, or it is empty. A folder with files in it is never used, so that nothing of the user is overwritten.
	/// </summary>
	/// <param name="folder">The folder.</param>
	/// <returns><see langword="true"/> when the folder is missing or empty.</returns>
	public static bool IsAvailable(string folder)
		=> FolderOperations.IsMissingOrEmpty(folder);
}
