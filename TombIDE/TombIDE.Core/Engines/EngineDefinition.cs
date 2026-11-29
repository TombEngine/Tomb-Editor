using System.Collections.Generic;

namespace TombIDE.Core.Engines;

/// <summary>
/// Everything that is data about an engine: names, folders, executables, script layout, features and rules. One record exists for each built-in engine (see
/// <see cref="BuiltInEngines"/>). The few behaviours that are code (the TRX version mapping, telling the TRX games apart) are services in this folder.
/// </summary>
public sealed record EngineDefinition
{
	/// <summary>The id of the engine, as a project stores it.</summary>
	public required string Id { get; init; }

	/// <summary>The name of the engine.</summary>
	public required string DisplayName { get; init; }

	/// <summary>
	/// The level format that the level editor compiles for, as the name of the level editor's game version (<c>TR1X</c>, not <c>TR1</c>): it is written into the
	/// level project.
	/// </summary>
	public required string LevelFormat { get; init; }

	/// <summary>
	/// The name of the picture of the level badge of the engine (<c>TEN_LVL</c>), the small mark that a list of projects shows after the name of a project. Engines of one game family
	/// can share a badge.
	/// </summary>
	public required string LevelBadge { get; init; }

	/// <summary>The id of the script profile of the Scripting Studio.</summary>
	public required string ScriptProfile { get; init; }

	/// <summary>The extension of the level data files, with the dot.</summary>
	public required string DataFileExtension { get; init; }

	/// <summary>The executable.</summary>
	public required ExecutableRules Executables { get; init; }

	/// <summary>The script layout.</summary>
	public required ScriptLayout Script { get; init; }

	/// <summary>Where the installed version of the engine is read from.</summary>
	public required VersionSource InstalledVersion { get; init; }

	/// <summary>What a new level gets and how its scripts work.</summary>
	public required LevelDefaults Levels { get; init; }

	/// <summary>What a release archive contains.</summary>
	public required ReleaseLayout Release { get; init; }

	/// <summary>The logs and error dumps that the engine writes into its folder: Delete Logs moves them into the recycle bin.</summary>
	public LogLayout Logs { get; init; } = LogLayout.Standard;

	/// <summary>What a new project of the engine is made of.</summary>
	public required InstallLayout Install { get; init; }

	/// <summary>The pictures of the game that the Game page changes (plan step 8.2a); an engine with none has no image slots.</summary>
	public EngineImages Images { get; init; } = EngineImages.None;

	/// <summary>The optional features.</summary>
	public EngineFeatures Features { get; init; } = EngineFeatures.None;

	/// <summary>How the engine is updated, or <see langword="null"/> when the IDE cannot update it.</summary>
	public UpdateRules? Update { get; init; }

	/// <summary>What tells the game apart from the other games of the same executable, or <see langword="null"/> for an engine that has an executable of its own.</summary>
	public TrxIdentity? Trx { get; init; }

	/// <summary>Whether the engine is offered when a new project is created.</summary>
	public bool OfferedForNewProjects { get; init; } = true;

	/// <summary>The position in the list of engines of a new project.</summary>
	public int ListOrder { get; init; }

	/// <summary>The address of the music pack that a new project downloads, or <see langword="null"/> for an engine without one.</summary>
	public string? MusicPackUrl { get; init; }

	/// <summary>The files that a new project copies from an audio folder of the original game, or an empty list. They go into the audio folder of the engine.</summary>
	public IReadOnlyList<string> OriginalAudioFiles { get; init; } = [];
}
