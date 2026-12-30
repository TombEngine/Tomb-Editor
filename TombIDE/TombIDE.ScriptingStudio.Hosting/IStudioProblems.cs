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
