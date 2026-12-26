namespace TombIDE.Core.Projects;

/// <summary>
/// What is wrong with a project that cannot be opened as it is. The user interface turns it into a message.
/// </summary>
public enum ProjectProblem
{
	/// <summary>The project folder does not exist.</summary>
	ProjectFolderMissing,

	/// <summary>The project folder is called <c>Engine</c>, which is the name of the folder inside a project and cannot be told from it.</summary>
	ProjectFolderNamedEngine,

	/// <summary>The script folder does not exist.</summary>
	ScriptFolderMissing,

	/// <summary>The levels folder does not exist.</summary>
	LevelsFolderMissing,

	/// <summary>The engine executable was not found.</summary>
	EngineExecutableMissing,

	/// <summary>The main script of the engine is not in the script folder.</summary>
	MainScriptMissing,

	/// <summary>The file with the strings of the default language is not in the script folder.</summary>
	LanguageFileMissing
}
