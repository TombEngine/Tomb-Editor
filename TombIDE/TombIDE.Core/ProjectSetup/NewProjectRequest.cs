using TombIDE.Core.EnginePackages;
using TombIDE.Core.Projects;

namespace TombIDE.Core.ProjectSetup;

/// <summary>
/// What the user chose for a new project.
/// </summary>
public sealed record NewProjectRequest
{
	/// <summary>The name of the project, as the user typed it. The project file is named after a sanitized form of it.</summary>
	public required string Name { get; init; }

	/// <summary>The project folder: the folder that is created and filled. It must be missing or empty.</summary>
	public required string ProjectFolder { get; init; }

	/// <summary>The id of the engine. The engine must be one that new projects are offered.</summary>
	public required string Engine { get; init; }

	/// <summary>The package that the engine is installed from, and the source that it came from.</summary>
	public required EnginePackage Package { get; init; }

	/// <summary>The source of <see cref="Package"/>, which gives the file and checks it.</summary>
	public required IEnginePackageSource PackageSource { get; init; }

	/// <summary>The levels folder, or <see langword="null"/> for the <c>Levels</c> folder of the project. A folder that exists must be empty.</summary>
	public string? LevelsFolder { get; init; }

	/// <summary>The script folder of an engine whose script folder the user chooses, or <see langword="null"/> for the default folder. A folder that exists must be empty.</summary>
	public string? ScriptFolder { get; init; }

	/// <summary>The plugins folder of an engine with plugins, or <see langword="null"/> for the default folder. A folder that exists must be empty.</summary>
	public string? PluginsFolder { get; init; }

	/// <summary>Whether the optional FLEP component is added; only an engine that has one takes it.</summary>
	public bool IncludeFlep { get; init; }

	/// <summary>
	/// The zip file with the music of the game for an engine that has a music pack (<see cref="Engines.EngineDefinition.MusicPackUrl"/>), or <see langword="null"/> to create the
	/// project without music. It is extracted into the engine folder.
	/// </summary>
	public string? MusicPackArchive { get; init; }

	/// <summary>
	/// The audio folder of an original copy of the game, for an engine that copies files from it (<see cref="Engines.EngineDefinition.OriginalAudioFiles"/>), or
	/// <see langword="null"/> to skip the step. Every file that the engine names must be in it.
	/// </summary>
	public string? OriginalAudioFolder { get; init; }
}

/// <summary>
/// What was created.
/// </summary>
/// <param name="Project">The new project, as it opens.</param>
public sealed record ProjectCreationResult(Project Project);

/// <summary>
/// The step that a project creation is at.
/// </summary>
public enum ProjectCreationStep
{
	/// <summary>The package is made available and the folders are prepared.</summary>
	Preparing,

	/// <summary>The archives are extracted into the project folder.</summary>
	Extracting,

	/// <summary>The music and audio files are added and the files of the engine are finished.</summary>
	Finishing,

	/// <summary>The launcher is added to the project.</summary>
	AddingLauncher,

	/// <summary>The project file is written.</summary>
	Saving
}

/// <summary>
/// How far a project creation is.
/// </summary>
/// <param name="Step">The step that is running.</param>
/// <param name="Fraction">The part of the whole work that is done, from 0 to 1.</param>
public sealed record ProjectCreationProgress(ProjectCreationStep Step, double Fraction);
