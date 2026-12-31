using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Threading;
using System.Threading.Tasks;
using TombLib.Extensions;

namespace TombIDE.Extensions;

/// <summary>
/// Builds the levels and the script of the open projects as TombIDE does. An extension can build everything before it packs a test version, or keep a list of how long the builds took and what they warned
/// about. It can be used on any thread.
/// Only TombIDE implements it, and a later version can add members.
/// </summary>
/// <remarks>
/// The events are raised on the UI thread in a turn after the build (<see cref="TombLib.Extensions.IProgram"/> says how handlers work), whoever asked for it. A build that did not begin raises nothing.
/// </remarks>
public interface IProjectBuilds
{
	/// <summary>Raised when a build of levels ended in any way.</summary>
	event Func<LevelBuildNotice, Task> LevelBuildEnded;

	/// <summary>Raised when a build of the script ended, also one that failed. One that was cancelled, or that a newer build took over, is not told.</summary>
	event Func<ScriptBuildNotice, Task> ScriptBuildEnded;

	/// <summary>
	/// Builds levels in Tomb Editor and waits for the end. The build shows in the Level Manager, where the user can cancel it, and waits for a build that runs already.
	/// </summary>
	/// <param name="project">The project.</param>
	/// <param name="folders">The folders of the levels (<see cref="ProjectLevel.Folder"/>), or <see langword="null"/> for all levels. They are built in the order of the list in TombIDE.</param>
	/// <param name="cancellationToken">Ends the build. The user can end it too. The levels that were finished stay built.</param>
	/// <returns>How the build ended; it is <see cref="BuildEnd.Failed"/> when a level could not be built, and <see cref="LevelBuildOutcome.Levels"/> tells which.</returns>
	Task<LevelBuildOutcome> BuildLevelsAsync(ProjectId project, IReadOnlyList<string>? folders = null, CancellationToken cancellationToken = default);

	/// <summary>
	/// Builds the script as the command Build of the script editor does, which saves the open script files first, and waits for the end.
	/// </summary>
	/// <param name="project">The project.</param>
	/// <param name="cancellationToken">Ends the build.</param>
	/// <returns>
	/// How the build ended; it is <see cref="BuildEnd.Failed"/> when the compiler found errors (<see cref="ScriptBuildOutcome.Problems"/>), <see cref="BuildEnd.Cancelled"/> also when a newer build took over,
	/// and refused for an engine whose script is not compiled.
	/// </returns>
	Task<ScriptBuildOutcome> BuildScriptAsync(ProjectId project, CancellationToken cancellationToken = default);
}

/// <summary>
/// How a build of a project ended.
/// </summary>
/// <param name="End">How it ended.</param>
public abstract record ProjectBuildOutcome(BuildEnd End)
{
	/// <summary>Gets why the build failed or was refused, in the language of the user, or <see langword="null"/>.</summary>
	public string? Reason { get; init; }

	/// <summary>Gets why the build was refused, for the code of the extension, or <see langword="null"/> when it was not.</summary>
	public RefusalKind? Refusal { get; init; }
}

/// <summary>
/// How a build of levels ended.
/// </summary>
/// <param name="End">How it ended.</param>
public sealed record LevelBuildOutcome(BuildEnd End) : ProjectBuildOutcome(End)
{
	/// <summary>Gets the levels that Tomb Editor finished or could not build, in the order in which it came to them. When the build ended early, these are the ones that it had come to by then.</summary>
	public IReadOnlyList<ProjectLevelBuild> Levels { get; init; } = [];

	/// <summary>
	/// Gets the folders of the levels that were to be built and are not in <see cref="Levels"/>: those that Tomb Editor had not finished when the build ended early, and those that have no <c>.prj2</c> file.
	/// </summary>
	/// <remarks>
	/// When all levels were to be built and the build was cancelled before TombIDE had listed them, there are none. A <see cref="LevelBuildNotice"/> does not name the levels without a file, because they are left out before the build begins.
	/// </remarks>
	public IReadOnlyList<string> Skipped { get; init; } = [];

	/// <summary>Gets what made the build fail as a whole, or <see langword="null"/> when it did not fail. <see cref="ProjectBuildOutcome.Reason"/> has the words for the user.</summary>
	[Experimental(ExperimentalTypes.Projects)]
	public LevelBuildFailure? Failure { get; init; }
}

/// <summary>
/// What makes a build of levels fail. Later versions can add values.
/// </summary>
[Experimental(ExperimentalTypes.Projects)]
public enum LevelBuildFailure
{
	/// <summary>Tomb Editor came to every level, and at least one could not be built. The others were.</summary>
	LevelNotBuilt,

	/// <summary>Tomb Editor is missing or could not start, so no level was built.</summary>
	NotStarted,

	/// <summary>Tomb Editor ended before it was done: it crashed, or something closed it. The levels that it had finished are built.</summary>
	Crashed,

	/// <summary>Tomb Editor stopped with an error that belongs to no level.</summary>
	Error
}

/// <summary>
/// What became of one level of a build.
/// </summary>
/// <param name="Folder">The folder of the level (<see cref="ProjectLevel.Folder"/>).</param>
/// <param name="End">Whether the level was built: <see cref="BuildEnd.Done"/> or <see cref="BuildEnd.Failed"/>.</param>
public sealed record ProjectLevelBuild(string Folder, BuildEnd End)
{
	/// <summary>Gets the full path of the level file for the game, or <see langword="null"/> when there is none.</summary>
	public string? FileName { get; init; }

	/// <summary>Gets why the level was not built, as TombIDE shows it, or <see langword="null"/>.</summary>
	public string? Reason { get; init; }

	/// <summary>Gets what Tomb Editor warned about.</summary>
	public IReadOnlyList<string> Warnings { get; init; } = [];
}

/// <summary>
/// How a build of a script ended.
/// </summary>
/// <param name="End">How it ended.</param>
public sealed record ScriptBuildOutcome(BuildEnd End) : ProjectBuildOutcome(End)
{
	/// <summary>Gets what the compiler found.</summary>
	public IReadOnlyList<ScriptProblem> Problems { get; init; } = [];

	/// <summary>Gets how long the compiler ran.</summary>
	public TimeSpan Duration { get; init; }
}

/// <summary>
/// Tells that a build of levels ended.
/// </summary>
/// <param name="Project">The project.</param>
/// <param name="Outcome">How it ended.</param>
public sealed record LevelBuildNotice(ProjectId Project, LevelBuildOutcome Outcome);

/// <summary>
/// Tells that a build of a script ended.
/// </summary>
/// <param name="Project">The project.</param>
/// <param name="Outcome">How it ended.</param>
public sealed record ScriptBuildNotice(ProjectId Project, ScriptBuildOutcome Outcome)
{
	/// <summary>Gets a value indicating whether TombIDE built the script because the user saved a file.</summary>
	public bool IsAfterSave { get; init; }
}
