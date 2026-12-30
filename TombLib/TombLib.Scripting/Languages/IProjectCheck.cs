using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using TombLib.Scripting.Building;

namespace TombLib.Scripting.Languages;

/// <summary>
/// Checks the whole script of a project on request, for a language whose files only mean something together. What the language publishes by itself, a moment after each change, is not touched by it.
/// </summary>
public interface IProjectCheck
{
	/// <summary>
	/// Checks the script as it is now, with the unsaved texts of the open documents. Call it on the thread of the editors.
	/// </summary>
	/// <param name="cancellationToken">A token that cancels the check.</param>
	/// <returns>What was found.</returns>
	Task<ProjectCheckResult> CheckAsync(CancellationToken cancellationToken = default);
}

/// <summary>
/// What a check of the whole script found.
/// </summary>
/// <param name="Problems">The problems of all files, and those that belong to none.</param>
/// <param name="Files">The full paths of the files that belong to the script. The language reads no other one.</param>
/// <param name="IsStopped">Whether the check ended at an error, so what comes after it was not checked.</param>
public sealed record ProjectCheckResult(IReadOnlyList<ScriptProblem> Problems, IReadOnlyList<string> Files, bool IsStopped);
