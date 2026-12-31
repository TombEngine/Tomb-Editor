namespace TombIDE.Core.Build;

/// <summary>
/// One thing that the build reports, in the order that Tomb Editor writes it (see <see cref="BuildOutputParser"/>).
/// </summary>
public abstract record BuildEvent;

/// <summary>The batch build starts.</summary>
/// <param name="LevelCount">The number of entries of the batch list.</param>
public sealed record BuildStarted(int LevelCount) : BuildEvent;

/// <summary>The build of one level starts.</summary>
/// <param name="Index">The number of the level, from 1.</param>
/// <param name="LevelCount">The number of entries of the batch list.</param>
/// <param name="Prj2Path">The <c>.prj2</c> file.</param>
public sealed record LevelBuildStarted(int Index, int LevelCount, string Prj2Path) : BuildEvent;

/// <summary>The loader or the compiler reports progress.</summary>
/// <param name="Index">The number of the level, from 1.</param>
/// <param name="Percent">A whole number from 0 to 100, or <see langword="null"/> when the message has none.</param>
/// <param name="Text">The message; it can be empty.</param>
public sealed record BuildProgress(int Index, int? Percent, string Text) : BuildEvent;

/// <summary>A message of the loader or the compiler.</summary>
/// <param name="Index">The number of the level, from 1; 0 for a message that belongs to no level.</param>
/// <param name="IsWarning">Whether it is a warning, as opposed to information.</param>
/// <param name="Text">The message.</param>
public sealed record BuildNote(int Index, bool IsWarning, string Text) : BuildEvent;

/// <summary>The build of one level is finished.</summary>
/// <param name="Index">The number of the level, from 1.</param>
/// <param name="Status">What happened to it.</param>
/// <param name="Reason">Why the level was not built: the name of the reason that Tomb Editor gives (<c>NO_WAD</c>, <c>WAD_MISSING</c>, <c>COMPILE_FAILED</c> and so on), or <see langword="null"/> for a level that was built.</param>
/// <param name="OutputPath">The compiled level of a level that was built; otherwise <see langword="null"/>.</param>
/// <param name="Text">A sentence for the user; it can be empty.</param>
public sealed record LevelBuildFinished(int Index, LevelBuildStatus Status, string? Reason, string? OutputPath, string Text) : BuildEvent;

/// <summary>Something stopped the build outside of a level (the arguments, or the start of Tomb Editor).</summary>
/// <param name="Code">The name of the exit code that Tomb Editor gives (<c>INVALID_ARGUMENTS</c>, <c>STARTUP_FAILED</c>, <c>UNEXPECTED_ERROR</c>).</param>
/// <param name="Text">A sentence for the user.</param>
public sealed record BuildErrorReported(string Code, string Text) : BuildEvent;

/// <summary>The last line of the report.</summary>
/// <param name="Succeeded">The number of levels that were built.</param>
/// <param name="Failed">The number of levels that were not built.</param>
/// <param name="Skipped">The number of entries that were left alone.</param>
/// <param name="ExitCode">The exit code that Tomb Editor ends with.</param>
public sealed record BuildEnded(int Succeeded, int Failed, int Skipped, int ExitCode) : BuildEvent;

/// <summary>A line that is not part of the report: the program wrote it as plain text, or the line is of a kind that this version does not know.</summary>
/// <param name="Text">The line.</param>
/// <param name="IsError">Whether it came from the error stream of the program.</param>
public sealed record BuildText(string Text, bool IsError) : BuildEvent;

/// <summary>What happened to a level of a batch build.</summary>
public enum LevelBuildStatus
{
	/// <summary>The level was built.</summary>
	Succeeded,

	/// <summary>The level was not built.</summary>
	Failed,

	/// <summary>The entry was left alone: it is not a <c>.prj2</c> file.</summary>
	Skipped,

	/// <summary>The build was canceled while the level was built.</summary>
	Canceled
}
