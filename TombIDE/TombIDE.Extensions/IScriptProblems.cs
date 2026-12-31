using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Threading;
using System.Threading.Tasks;
using TombLib.Extensions;

namespace TombIDE.Extensions;

/// <summary>
/// The Problems list of the script editor. An extension can write a report of it, and add lines of its own, such as names that break a rule or words that are spelled wrong; the user goes to their places as
/// to those of the languages. It can be used on any thread.
/// Only TombIDE implements it, and a later version can add members.
/// </summary>
public interface IScriptProblems
{
	/// <summary>
	/// Raised when the list of a project is different, on the UI thread in a turn after the change (<see cref="TombLib.Extensions.IProgram"/> says how handlers work). The languages check the scripts
	/// while the user types, so it can come often.
	/// </summary>
	event Func<ScriptEditorNotice, Task> Changed;

	/// <summary>
	/// Reads the list. It waits until the languages have checked the texts as they are now, for some seconds at most.
	/// </summary>
	/// <param name="project">The project.</param>
	/// <param name="cancellationToken">Cancels the wait.</param>
	/// <returns>The problems, or <see langword="null"/> when the project is not open.</returns>
	Task<ScriptProblems?> ReadAsync(ProjectId project, CancellationToken cancellationToken = default);

	/// <summary>
	/// Reads the list, and waits until the languages have checked the texts as they are now, or until the limit is over.
	/// </summary>
	/// <param name="project">The project.</param>
	/// <param name="limit">The longest wait; about a second is needed at least to be sure. <see cref="TimeSpan.Zero"/> reads the list as it is.</param>
	/// <param name="cancellationToken">Cancels the wait.</param>
	/// <returns>The problems, or <see langword="null"/> when the project is not open. <see cref="ScriptProblems.IsComplete"/> tells whether the languages were done.</returns>
	/// <remarks>
	/// Only of an open file it is known whether it was checked as it is now. A language that checks the closed files too does so by itself, and its lines of them can come later
	/// (<see cref="Changed"/>).
	/// </remarks>
	Task<ScriptProblems?> ReadAsync(ProjectId project, TimeSpan limit, CancellationToken cancellationToken = default);

	/// <summary>
	/// Checks script files as they are now, with what the user has typed in them, and waits for the result. The files can be closed. An extension can tell what its formatter broke, or look at every file
	/// in which it renamed something.
	/// </summary>
	/// <param name="project">The project.</param>
	/// <param name="fileNames">The files: full paths, or paths that start at the script folder.</param>
	/// <param name="limit">The longest wait. A file whose check is not done by then is in <see cref="ScriptCheck.Unchecked"/>.</param>
	/// <param name="cancellationToken">Cancels the check.</param>
	/// <returns>The result, or <see langword="null"/> when the project is not open.</returns>
	/// <remarks>
	/// It goes as far as the checks of the language do. The scripts of TR4 and TRNG are compiled as a whole, the game flows of the other engines are checked file by file, and of Lua only the open files are
	/// checked. Look at <see cref="ScriptCheck.Unchecked"/> before you tell the user that all is well.
	/// </remarks>
	[Experimental(ExperimentalTypes.Projects)]
	Task<ScriptCheck?> CheckAsync(ProjectId project, IReadOnlyList<string> fileNames, TimeSpan limit, CancellationToken cancellationToken = default);

	/// <summary>
	/// Replaces the lines that this extension has in the list. They stay until it replaces them or the project is closed, and do not follow what the user types.
	/// </summary>
	/// <param name="project">The project.</param>
	/// <param name="problems">The lines; none takes them out. <see cref="ScriptProblem.Source"/> is left out, because the list names the extension.</param>
	/// <returns><see langword="false"/> when the project is not open.</returns>
	bool Set(ProjectId project, IReadOnlyList<ScriptProblem> problems);
}

/// <summary>
/// The Problems list of a project as it was when the extension asked for it.
/// </summary>
/// <param name="Items">The problems of all sources: the languages, the last build and the extensions.</param>
/// <param name="IsComplete">Whether the languages have checked the present text of every open file. It is <see langword="false"/> when the time was over before that was known.</param>
public sealed record ScriptProblems(IReadOnlyList<ScriptProblem> Items, bool IsComplete)
{
	/// <summary>
	/// Gets the full paths of the open files whose present text was not checked in time. A file whose language does not tell which text it has checked is not named, so the list can be empty although
	/// <see cref="IsComplete"/> is <see langword="false"/>.
	/// </summary>
	public IReadOnlyList<string> Unchecked { get; init; } = [];
}

/// <summary>
/// A line of the Problems list.
/// </summary>
/// <param name="FileName">The full path of the file, or a path that starts at the script folder; <see langword="null"/> for a problem that belongs to no file.</param>
/// <param name="Range">The place in the file, or <see langword="null"/> for the whole file.</param>
/// <param name="Kind">How bad it is.</param>
/// <param name="Message">What the user reads.</param>
public sealed record ScriptProblem(string? FileName, TextRange? Range, MessageKind Kind, string Message)
{
	/// <summary>Gets who found the problem, as the list names it.</summary>
	public string Source { get; init; } = string.Empty;

	/// <summary>
	/// Gets the short name of the rule that the text breaks, such as <c>unused-local</c>, or <see langword="null"/> when who found the problem gives it none. The list shows it, and unlike
	/// <see cref="Message"/> it is not written in the language of the user, so an extension can count or leave out the problems of one kind by it.
	/// </summary>
	[Experimental(ExperimentalTypes.Projects)]
	public string? Code { get; init; }
}
