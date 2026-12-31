using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;

namespace TombIDE.Extensions;

/// <summary>
/// What the languages found in the script files that an extension named (<see cref="IScriptProblems.CheckAsync"/>).
/// </summary>
/// <param name="Items">The problems in the files. When a language stopped at an error, that error is among them, also when it is in another file.</param>
[Experimental(ExperimentalTypes.Projects)]
public sealed record ScriptCheck(IReadOnlyList<ScriptProblem> Items)
{
	/// <summary>Gets the files that were not checked, or not to the end. It is empty when all of them were.</summary>
	public IReadOnlyList<UncheckedScript> Unchecked { get; init; } = [];
}

/// <summary>
/// A file that was not checked.
/// </summary>
/// <param name="FileName">The file as the extension named it.</param>
/// <param name="Reason">Why it was not checked.</param>
[Experimental(ExperimentalTypes.Projects)]
public sealed record UncheckedScript(string FileName, UncheckedReason Reason);

/// <summary>
/// Why a script file was not checked. Later versions can add values.
/// </summary>
[Experimental(ExperimentalTypes.Projects)]
public enum UncheckedReason
{
	/// <summary>The script folder has no such file.</summary>
	NoSuchFile,

	/// <summary>TombIDE has no checks for such a file.</summary>
	NoChecks,

	/// <summary>The language checks only open files, and this one is closed. It can be checked once <see cref="IProjectScripts.ShowAsync"/> has opened it.</summary>
	NotOpen,

	/// <summary>The language reads only what the script uses, and it does not use this file.</summary>
	NotUsed,

	/// <summary>The language stopped at an error, in this file or in one before it. More can be wrong after it.</summary>
	StoppedAtError,

	/// <summary>The file was checked, but the language does not say whether that was its present text.</summary>
	NotConfirmed,

	/// <summary>The time was over.</summary>
	NotInTime,

	/// <summary>The file could not be read, or the check failed.</summary>
	Failed
}
