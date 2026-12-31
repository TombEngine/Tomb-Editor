using System.Collections.Generic;
using System.Linq;

namespace TombIDE.Core.Build;

/// <summary>
/// How a batch build ended.
/// </summary>
public enum BuildOutcome
{
	/// <summary>Every level that is a <c>.prj2</c> file was built.</summary>
	Succeeded,

	/// <summary>The build finished and at least one level was not built; the others were.</summary>
	LevelsFailed,

	/// <summary>The build was canceled. The levels that finished before are in <see cref="BuildResult.Levels"/>.</summary>
	Canceled,

	/// <summary>Tomb Editor did not accept the batch list.</summary>
	InvalidArguments,

	/// <summary>Tomb Editor could not start (its catalogs are missing or broken).</summary>
	StartupFailed,

	/// <summary>Something that nobody expected stopped Tomb Editor.</summary>
	UnexpectedError,

	/// <summary>Tomb Editor ended without finishing its report, or with an exit code that this version does not know (it crashed, or it was closed).</summary>
	Crashed,

	/// <summary>Tomb Editor is not at the path that the build was given, or cannot be started.</summary>
	EditorUnavailable,

	/// <summary>The request has no level to build.</summary>
	NothingToBuild
}

/// <summary>
/// What a batch build did.
/// </summary>
/// <param name="Outcome">How it ended.</param>
/// <param name="ExitCode">The exit code of Tomb Editor, or <see langword="null"/> when it did not run.</param>
/// <param name="Levels">The levels that Tomb Editor finished, in the order of the list.</param>
/// <param name="Message">What went wrong when the build did not start or stopped outside of a level, or <see langword="null"/>.</param>
public sealed record BuildResult(BuildOutcome Outcome, int? ExitCode, IReadOnlyList<LevelBuildResult> Levels, string? Message)
{
	/// <summary>The levels that were built.</summary>
	public IEnumerable<LevelBuildResult> Built => Levels.Where(static level => level.Status == LevelBuildStatus.Succeeded);

	/// <summary>The levels that were not built.</summary>
	public IEnumerable<LevelBuildResult> Failed => Levels.Where(static level => level.Status is LevelBuildStatus.Failed);

	/// <summary>Whether the build ended with every level built.</summary>
	public bool IsSuccess => Outcome == BuildOutcome.Succeeded;
}

/// <summary>
/// What happened to one level of a batch build.
/// </summary>
/// <param name="Index">The number of the level in the batch list, from 1.</param>
/// <param name="Prj2Path">The <c>.prj2</c> file.</param>
/// <param name="Status">What happened.</param>
/// <param name="Reason">Why the level was not built (<c>NO_WAD</c>, <c>WAD_MISSING</c>, <c>TEXTURE_MISSING</c>, <c>OPEN_FAILED</c>, <c>COMPILE_FAILED</c> and so on), or <see langword="null"/>.</param>
/// <param name="OutputPath">The compiled level, or <see langword="null"/>.</param>
/// <param name="Message">A sentence for the user, or <see langword="null"/>.</param>
/// <param name="Warnings">The warnings that the loader and the compiler gave for the level.</param>
public sealed record LevelBuildResult(
	int Index,
	string Prj2Path,
	LevelBuildStatus Status,
	string? Reason,
	string? OutputPath,
	string? Message,
	IReadOnlyList<string> Warnings);
