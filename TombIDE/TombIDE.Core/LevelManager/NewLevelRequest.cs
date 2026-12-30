using System.Collections.Generic;
using TombIDE.Core.ProjectSetup;
using TombIDE.Core.Projects;

namespace TombIDE.Core.LevelManager;

/// <summary>
/// What the user chose for a new level.
/// </summary>
public sealed record NewLevelRequest
{
	/// <summary>The name of the level, as the user typed it. Characters that a path or a script cannot have are removed.</summary>
	public required string Name { get; init; }

	/// <summary>The name of the data file of the level, without its extension; see <see cref="LevelNames.SuggestDataFileName"/>.</summary>
	public required string DataFileName { get; init; }

	/// <summary>Whether the level is registered in the scripts of the engine: the result then has a <see cref="ScriptRegistration"/> for the Scripting Studio.</summary>
	public bool GenerateScript { get; init; }

	/// <summary>The ambient sound or track of the level, for the script.</summary>
	public int AmbientSoundId { get; init; }

	/// <summary>Whether the level has a horizon, for the script. An engine without the option ignores it.</summary>
	public bool EnableHorizon { get; init; }
}

/// <summary>
/// What a new level made.
/// </summary>
/// <param name="Project">The project with the new level in its document.</param>
/// <param name="Level">The new level.</param>
/// <param name="Registration">The request to register the level in the scripts, or <see langword="null"/> when none was asked for.</param>
public sealed record LevelCreationResult(Project Project, ProjectLevel Level, ScriptRegistration? Registration);

/// <summary>
/// How a level is imported.
/// </summary>
public enum LevelImportMode
{
	/// <summary>Copy only the <c>.prj2</c> file that the user named into a new folder of the levels folder.</summary>
	CopySpecifiedFile,

	/// <summary>Copy the <c>.prj2</c> files that the user selected into a new folder of the levels folder.</summary>
	CopySelectedFiles,

	/// <summary>Keep the files where they are: the folder is listed as an external level.</summary>
	KeepInPlace
}

/// <summary>
/// What the user chose for an imported level.
/// </summary>
public sealed record ImportLevelRequest
{
	/// <summary>The name of the level, as the user typed it.</summary>
	public required string Name { get; init; }

	/// <summary>The name of the data file of the level, without its extension.</summary>
	public required string DataFileName { get; init; }

	/// <summary>The <c>.prj2</c> file that the user named.</summary>
	public required string SourcePrj2File { get; init; }

	/// <summary>How the level is imported.</summary>
	public required LevelImportMode Mode { get; init; }

	/// <summary>For <see cref="LevelImportMode.CopySelectedFiles"/>: the files to copy, which are in the folder of <see cref="SourcePrj2File"/>.</summary>
	public IReadOnlyList<string> SelectedFiles { get; init; } = [];

	/// <summary>For <see cref="LevelImportMode.KeepInPlace"/>: whether the game settings of the <c>.prj2</c> files of the folder are set to those of the project. The copy modes always do it.</summary>
	public bool UpdateGameSettings { get; init; }

	/// <summary>Whether the level is registered in the scripts of the engine.</summary>
	public bool GenerateScript { get; init; }

	/// <summary>The ambient sound or track of the level, for the script.</summary>
	public int AmbientSoundId { get; init; }

	/// <summary>Whether the level has a horizon, for the script.</summary>
	public bool EnableHorizon { get; init; }
}

/// <summary>
/// What an import of a level made.
/// </summary>
/// <param name="Project">The project with the imported level in its document.</param>
/// <param name="Level">The imported level.</param>
/// <param name="Registration">The request to register the level in the scripts, or <see langword="null"/> when none was asked for.</param>
/// <param name="Failures">The <c>.prj2</c> files whose game settings could not be updated; the level is imported anyway.</param>
/// <param name="Repairs">The <c>.prj2</c> files whose level was repaired when it was updated; the user is told about them.</param>
public sealed record LevelImportResult(Project Project, ProjectLevel Level, ScriptRegistration? Registration, IReadOnlyList<Prj2UpdateFailure> Failures, IReadOnlyList<Prj2Repair> Repairs);

/// <summary>
/// How far an import of a level is.
/// </summary>
/// <param name="Processed">The number of steps that are done (a file that is copied, a file that is updated).</param>
/// <param name="Total">The number of steps of the import.</param>
/// <param name="CurrentFile">The file that was done last, or <see langword="null"/> before the first one.</param>
public sealed record LevelImportProgress(int Processed, int Total, string? CurrentFile)
{
	/// <summary>Gets a value indicating whether <see cref="CurrentFile"/> was written with the game settings of the project; <see langword="false"/> for a file that was copied, that had them or that failed.</summary>
	public bool WasUpdated { get; init; }
}
