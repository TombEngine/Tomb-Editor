using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;

namespace TombIDE.Extensions;

/// <summary>
/// More of an open project, as it was when the extension asked for it (<see cref="IOpenProjects.GetDetailsAsync"/>).
/// </summary>
[Experimental(ExperimentalTypes.Projects)]
public sealed record ProjectDetails
{
	/// <summary>Gets the name of the language that the project is written in, such as <c>English</c>.</summary>
	public required string DefaultLanguage { get; init; }

	/// <summary>Gets the names of all languages of the project.</summary>
	public required IReadOnlyList<string> Languages { get; init; }

	/// <summary>Gets the full path of the program that starts the game: the launcher of the project, or the engine when it has none. It is <see langword="null"/> when there is neither.</summary>
	public string? Launcher { get; init; }

	/// <summary>Gets the full path of the main script, or <see langword="null"/> when the script folder does not have it.</summary>
	public string? MainScript { get; init; }

	/// <summary>Gets what the project needs and does not have, or <see langword="null"/> when all of it is there. When several things are missing it is the first of them, in the order of the values.</summary>
	public ProjectProblem? Problem { get; init; }

	/// <summary>
	/// Gets a value indicating whether the project has the old structure without a folder for the engine, which the start page marks. It works all the same, but TombIDE does not update its engine.
	/// </summary>
	public bool HasOldStructure { get; init; }

	/// <summary>
	/// Gets what keeps the project from being changed at the moment, as the changes of the levels in <see cref="IProjectLevels"/> would say: a build or other work, an open window, or a project file that cannot be
	/// written. It is <see langword="null"/> when nothing does. A single change can still be refused for a reason of its own, such as a level that is open in Tomb Editor. The script entries can still be changed during a
	/// build of levels, and while the project file cannot be written.
	/// </summary>
	public ProjectObstacle? ChangeObstacle { get; init; }

	/// <summary>
	/// Gets a value indicating whether TombIDE keeps other running copies of itself out of the project for as long as it is open. It is <see langword="false"/> when it cannot, for example in a folder that
	/// is read-only; the project can then be open in two of them at once.
	/// </summary>
	public bool IsLockedForOthers { get; init; }
}

/// <summary>
/// What a project needs and does not have. Later versions can add values.
/// </summary>
[Experimental(ExperimentalTypes.Projects)]
public enum ProjectProblem
{
	/// <summary>The folder of the project is gone.</summary>
	NoProjectFolder,

	/// <summary>The folder of the project has the name <c>Engine</c>, which TombIDE takes for the folder of the engine in it.</summary>
	FolderNamedEngine,

	/// <summary>The script folder is gone.</summary>
	NoScriptFolder,

	/// <summary>The levels folder is gone.</summary>
	NoLevelsFolder,

	/// <summary>The program of the engine is not in the engine folder.</summary>
	NoEngine,

	/// <summary>The script folder does not have the main script.</summary>
	NoMainScript,

	/// <summary>The script folder does not have the file with the texts of the default language.</summary>
	NoLanguageFile
}
