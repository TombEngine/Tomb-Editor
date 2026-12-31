using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using TombLib.Scripting.Building;

namespace TombIDE.ScriptingStudio.Hosting;

/// <summary>
/// The Problems list of a project, for the host. The members are called on the UI thread, once the studio has started.
/// </summary>
public interface IStudioProblems
{
	/// <summary>Raised when the list is different.</summary>
	event EventHandler? Changed;

	/// <summary>
	/// Lists the problems of the scripts as they are now, each once.
	/// </summary>
	/// <param name="limit">The longest wait for the languages, which check the script a moment after a change, or <see langword="null"/> for the usual one of some seconds.</param>
	/// <param name="cancellationToken">A token that cancels the wait.</param>
	/// <returns>The problems.</returns>
	Task<StudioProblemList> ReadAsync(TimeSpan? limit = null, CancellationToken cancellationToken = default);

	/// <summary>
	/// Checks script files as they are now, open or not, as far as their languages can.
	/// </summary>
	/// <param name="paths">The files: full paths, or paths that start at the script folder.</param>
	/// <param name="limit">The longest wait.</param>
	/// <param name="cancellationToken">A token that cancels the check.</param>
	/// <returns>What was found, and which files were not checked.</returns>
	Task<StudioScriptCheck> CheckAsync(IReadOnlyList<string> paths, TimeSpan limit, CancellationToken cancellationToken = default);

	/// <summary>
	/// Replaces the lines that the host has added under the name of a source.
	/// </summary>
	/// <param name="source">The source as the list names it, which is none of the studio itself.</param>
	/// <param name="problems">The lines; an empty list takes them out.</param>
	void Set(string source, IReadOnlyList<ScriptProblem> problems);
}

/// <summary>
/// The problems of the scripts of a project.
/// </summary>
/// <param name="Problems">The problems, by file, severity and line.</param>
/// <param name="IsComplete">Whether the languages have checked every open text as it is now; <see langword="false"/> when the time was over before that was known.</param>
public sealed record StudioProblemList(IReadOnlyList<ScriptProblem> Problems, bool IsComplete)
{
	/// <summary>Gets the paths of the open files whose language says that it has not checked their present text yet.</summary>
	public IReadOnlyList<string> Unchecked { get; init; } = [];
}

/// <summary>
/// What a check of script files found.
/// </summary>
/// <param name="Problems">The problems of the files, and the error at which a language stopped.</param>
public sealed record StudioScriptCheck(IReadOnlyList<ScriptProblem> Problems)
{
	/// <summary>Gets the files that were not checked, or not to the end.</summary>
	public IReadOnlyList<StudioUncheckedScript> Unchecked { get; init; } = [];
}

/// <summary>
/// A file that was not checked.
/// </summary>
/// <param name="Path">The file as the caller named it.</param>
/// <param name="Reason">Why it was not checked.</param>
public sealed record StudioUncheckedScript(string Path, StudioUncheckedReason Reason);

/// <summary>
/// Why a script file was not checked.
/// </summary>
public enum StudioUncheckedReason
{
	/// <summary>The script folder has no such file.</summary>
	Missing,

	/// <summary>The studio has no checks for such a file.</summary>
	NoChecks,

	/// <summary>The language checks only the files that are open.</summary>
	NotOpen,

	/// <summary>The script does not use the file, so the language does not read it.</summary>
	NotUsed,

	/// <summary>The language stopped at an error, in this file or in one before it.</summary>
	Stopped,

	/// <summary>The language does not say which text it has checked.</summary>
	NotConfirmed,

	/// <summary>The time was over before.</summary>
	NotInTime,

	/// <summary>The file could not be read, or the check failed.</summary>
	Failed
}
