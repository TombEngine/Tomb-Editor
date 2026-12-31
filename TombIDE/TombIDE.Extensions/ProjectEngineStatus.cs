using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;

namespace TombIDE.Extensions;

/// <summary>
/// The version of the engine that a project has, and what TombIDE has for an update.
/// </summary>
/// <param name="Update">Whether there is an update.</param>
public sealed record ProjectEngineStatus(EngineUpdate Update)
{
	/// <summary>Gets the name of the engine, as TombIDE shows it.</summary>
	public required string EngineName { get; init; }

	/// <summary>Gets the version that the project has, or <see langword="null"/> when it cannot be read.</summary>
	public string? Installed { get; init; }

	/// <summary>Gets the newest version that TombIDE has, or <see langword="null"/> when it has none.</summary>
	public string? Latest { get; init; }

	/// <summary>
	/// Gets what an update to <see cref="Latest"/> would replace: paths of files and folders that start at the folder of the project. It is empty when TombIDE cannot update the project. An extension can warn
	/// about a file that the user has changed by hand.
	/// </summary>
	public IReadOnlyList<string> ReplacedPaths { get; init; } = [];

	/// <summary>
	/// Gets why TombIDE has no version to install, as the page Update Engine says it in the language of the user; <see langword="null"/> for <see cref="EngineUpdate.Available"/> and
	/// <see cref="EngineUpdate.UpToDate"/>.
	/// </summary>
	[Experimental(ExperimentalTypes.Projects)]
	public string? Reason { get; init; }

	/// <summary>Gets a value indicating whether TombIDE can install the version that the project has once more, for example to get back files that somebody changed. <see cref="ReplacedPaths"/> says which.</summary>
	[Experimental(ExperimentalTypes.Projects)]
	public bool CanReinstall { get; init; }

	/// <summary>
	/// Gets what keeps the user from installing <see cref="Latest"/> right now: a program of the project that runs, files that are open or cannot be written, a build, or a project of the old structure without
	/// a folder for the engine. It is empty when nothing does, and when TombIDE has no version to install.
	/// </summary>
	[Experimental(ExperimentalTypes.Projects)]
	public IReadOnlyList<ProjectObstacle> Obstacles { get; init; } = [];

	/// <summary>Gets where TombIDE has <see cref="Latest"/> from, or <see langword="null"/> when it has none.</summary>
	[Experimental(ExperimentalTypes.Projects)]
	public EngineSource? LatestSource { get; init; }
}

/// <summary>
/// Where TombIDE has a version of an engine from. Later versions can add values.
/// </summary>
[Experimental(ExperimentalTypes.Projects)]
public enum EngineSource
{
	/// <summary>It came with TombIDE.</summary>
	Program,

	/// <summary>The user gave it to TombIDE as a file.</summary>
	User
}

/// <summary>
/// Whether there is an update for the engine of a project. Later versions can add values.
/// </summary>
public enum EngineUpdate
{
	/// <summary>The project has the newest version that TombIDE has.</summary>
	UpToDate,

	/// <summary>TombIDE has a newer version and can install it. The user does that on the page Update Engine.</summary>
	Available,

	/// <summary>TombIDE cannot update the version that the project has. The user has to do it by hand.</summary>
	ByHandOnly,

	/// <summary>The version of the project is newer than the ones that TombIDE has.</summary>
	NewerInstalled,

	/// <summary>TombIDE has no version of the engine at the moment, so it cannot tell.</summary>
	Unknown,

	/// <summary>TombIDE does not update this engine.</summary>
	NotSupported
}
