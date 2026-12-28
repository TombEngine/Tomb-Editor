using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using TombLib.Extensions;

namespace TombIDE.Extensions;

/// <summary>
/// Builds the levels and the script of the open projects as TombIDE does. An extension can build everything before it packs a test version, or keep a list of how long the builds took and what they warned
/// about. It can be used on any thread.
/// </summary>
/// <remarks>
/// The events are raised on the UI thread in a turn after the build (<see cref="TombLib.Extensions.IProgram"/> says how handlers work), whoever asked for it. A build that was cancelled before it began is
/// not told.
/// </remarks>
public interface IProjectBuilds
{
	/// <summary>Raised when a build of levels ended, also one that failed or that the user cancelled.</summary>
	event Func<LevelsBuiltNotice, Task> LevelsBuilt;

	/// <summary>Raised when a build of the script ended, also one that failed. One that was cancelled, or that a newer build took over, is not told.</summary>
	event Func<ScriptBuiltNotice, Task> ScriptBuilt;

	/// <summary>
	/// Builds levels in Tomb Editor and waits for the end. The build shows in the Level Manager, where the user can cancel it, and waits for a build that runs already.
	/// </summary>
	/// <param name="project">The project.</param>
	/// <param name="folders">The folders of the levels (<see cref="ProjectLevel.Folder"/>), or <see langword="null"/> for all levels. They are built in the order of the list in TombIDE.</param>
	/// <param name="cancellationToken">Cancels the build. The levels that were finished stay built.</param>
	/// <returns>
	/// The outcome; it is <see cref="OutcomeKind.Done"/> when Tomb Editor went through the levels, also when it could not build some of them (<see cref="LevelBuildOutcome.Levels"/>).
	/// </returns>
	Task<LevelBuildOutcome> BuildLevelsAsync(ProjectId project, IReadOnlyList<string>? folders = null, CancellationToken cancellationToken = default);

	/// <summary>
	/// Builds the script as the command Build of the script editor does, which saves the open script files first, and waits for the end.
	/// </summary>
	/// <param name="project">The project.</param>
	/// <param name="cancellationToken">Cancels the build.</param>
	/// <returns>
	/// The outcome; it is <see cref="OutcomeKind.Done"/> when the script was compiled, also when that found errors (<see cref="ScriptBuildOutcome.IsSuccess"/>), and refused for an engine whose script is not
	/// compiled.
	/// </returns>
	Task<ScriptBuildOutcome> BuildScriptAsync(ProjectId project, CancellationToken cancellationToken = default);
}

/// <summary>
/// What became of a build of levels.
/// </summary>
/// <param name="Kind">How it ended.</param>
public sealed record LevelBuildOutcome(OutcomeKind Kind) : Outcome(Kind)
{
	/// <summary>Gets the levels that Tomb Editor finished, in the order in which it did. After a refusal, these are the ones that it had finished by then.</summary>
	public IReadOnlyList<BuiltLevel> Levels { get; init; } = [];
}

/// <summary>
/// What became of one level of a build.
/// </summary>
/// <param name="Folder">The folder of the level.</param>
/// <param name="IsSuccess">Whether the level was built.</param>
public sealed record BuiltLevel(string Folder, bool IsSuccess)
{
	/// <summary>Gets the full path of the compiled level, or <see langword="null"/> when there is none.</summary>
	public string? OutputFile { get; init; }

	/// <summary>Gets why the level was not built, as TombIDE shows it, or <see langword="null"/>.</summary>
	public string? Error { get; init; }

	/// <summary>Gets what Tomb Editor warned about.</summary>
	public IReadOnlyList<string> Warnings { get; init; } = [];
}

/// <summary>
/// What became of a build of a script.
/// </summary>
/// <param name="Kind">How it ended.</param>
public sealed record ScriptBuildOutcome(OutcomeKind Kind) : Outcome(Kind)
{
	/// <summary>Gets a value indicating whether the script was compiled without an error.</summary>
	public bool IsSuccess { get; init; }

	/// <summary>Gets what the compiler found.</summary>
	public IReadOnlyList<ScriptProblem> Problems { get; init; } = [];

	/// <summary>Gets how long the compiler ran.</summary>
	public TimeSpan Duration { get; init; }
}

/// <summary>
/// Tells that a build of levels ended.
/// </summary>
/// <param name="Project">The project.</param>
/// <param name="Outcome">What became of it.</param>
public sealed record LevelsBuiltNotice(ProjectId Project, LevelBuildOutcome Outcome);

/// <summary>
/// Tells that a build of a script ended.
/// </summary>
/// <param name="Project">The project.</param>
/// <param name="Outcome">What became of it.</param>
public sealed record ScriptBuiltNotice(ProjectId Project, ScriptBuildOutcome Outcome)
{
	/// <summary>Gets a value indicating whether TombIDE built the script because the user saved a file.</summary>
	public bool IsAfterSave { get; init; }
}
