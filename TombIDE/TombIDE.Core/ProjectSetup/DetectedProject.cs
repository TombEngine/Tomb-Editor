using System.Collections.Generic;
using TombIDE.Core.Engines;
using TombIDE.Core.Projects;

namespace TombIDE.Core.ProjectSetup;

/// <summary>
/// What the detection found in a project folder that the user wants to import.
/// </summary>
/// <param name="Name">The name of the project, which is the name of the project folder.</param>
/// <param name="Root">The project folder.</param>
/// <param name="Engine">The detected engine, or the engines that the user is asked to choose from.</param>
/// <param name="IsLegacyStructure">Whether the folder has the legacy project structure (no <c>Engine</c> folder and no launcher).</param>
/// <param name="Launcher">The file that launches the game: the launcher, or the engine executable when there is none.</param>
/// <param name="LevelsDirectory">The levels folder, or <see langword="null"/> when there is none.</param>
/// <param name="ScriptDirectory">The script folder, or <see langword="null"/> when none was found.</param>
/// <param name="ScriptFolder">
/// The script folder in the form that the project file stores (see <see cref="StoredPath"/>), for an engine whose script folder the user chooses: always set when a folder was
/// found, also when it is the default one. <see langword="null"/> for an engine with a fixed script folder, which the project file does not store, and when none was found.
/// </param>
/// <param name="PluginsDirectory">The plugins folder of an engine with plugins, or <see langword="null"/>.</param>
/// <param name="Issues">What the user has to look at.</param>
public sealed record DetectedProject(
	string Name,
	string Root,
	EngineDetection Engine,
	bool IsLegacyStructure,
	string? Launcher,
	string? LevelsDirectory,
	string? ScriptDirectory,
	string? ScriptFolder,
	string? PluginsDirectory,
	IReadOnlyList<DetectionIssue> Issues);

/// <summary>
/// Something that the detection of a project found wrong or missing. The user interface turns it into a message.
/// </summary>
public enum DetectionIssue
{
	/// <summary>No engine executable was found in the folder.</summary>
	EngineNotFound,

	/// <summary>The files do not tell which engine the project has, and the user has to choose.</summary>
	EngineAmbiguous,

	/// <summary>The script folder was not found, or several folders qualify and the user has to choose.</summary>
	ScriptFolderNotFound,

	/// <summary>The script folder was found, but the main script of the engine is not in it.</summary>
	MainScriptMissing,

	/// <summary>The project has no levels folder.</summary>
	LevelsFolderNotFound,

	/// <summary>
	/// A folder of the project is there and cannot be read (access is denied, or the disk reports an error), so what the detection did not find in it may be there. It is not
	/// an error of the detection: the project is reported with what could be read.
	/// </summary>
	FolderUnreadable
}
