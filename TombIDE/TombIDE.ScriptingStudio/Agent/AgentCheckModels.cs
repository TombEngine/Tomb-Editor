using System.Collections.Generic;
using System.ComponentModel;

namespace TombIDE.ScriptingStudio.Agent;

/// <summary>The arguments of <c>script.check</c>.</summary>
/// <param name="Paths">The files to check.</param>
/// <param name="TimeoutSeconds">How long to wait for the analysis.</param>
/// <param name="MaxProblems">The most problems to list.</param>
/// <param name="IncludeWarnings">Whether warnings are listed.</param>
internal sealed record CheckScriptArguments(
	[property: Description("The files to check, relative to the script folder. Empty checks the whole script: it waits for the open files and lists the problems of every file.")] string[]? Paths = null,
	[property: Description("How long to wait for the analysis to catch up, in seconds: 1 to 60. 10 by default. A check that times out still answers, and names the files that were not checked yet.")] int TimeoutSeconds = AgentCheckCommand.DefaultTimeoutSeconds,
	[property: Description("The most problems to list: 1 to 500. 100 by default. The counts are always complete.")] int MaxProblems = AgentCheckCommand.DefaultMaxProblems,
	[property: Description("True to list warnings with the errors. True by default; information and hints are never listed.")] bool IncludeWarnings = true);

/// <summary>What <c>script.check</c> knows of one file.</summary>
/// <param name="Path">The path.</param>
/// <param name="Errors">The number of errors.</param>
/// <param name="Warnings">The number of warnings.</param>
/// <param name="Analysis">How current the problems are.</param>
/// <param name="Version">The version of the text that the editor holds.</param>
internal sealed record CheckedFile(
	[property: Description("The path of the file, relative to the script folder.")] string Path,
	[property: Description("The number of errors of the file.")] int Errors,
	[property: Description("The number of warnings of the file.")] int Warnings,
	[property: Description("How current the problems are: Current (the analysis has seen the text the editor holds), Pending (the analysis did not catch up in time; check again) or Closed (no tab shows the file, so the problems are those of the last analysis of the file on the disk).")] string Analysis,
	[property: Description("The version of the text that the editor holds, as editor.applyChange and files.write answer it, or nothing for a file that no tab shows.")] long? Version);

/// <summary>One problem of <c>script.check</c>.</summary>
/// <param name="Path">The file.</param>
/// <param name="Line">The line.</param>
/// <param name="Character">The character.</param>
/// <param name="Severity">The severity.</param>
/// <param name="Message">The text.</param>
/// <param name="Code">The code.</param>
/// <param name="Source">The source.</param>
internal sealed record CheckedProblem(
	[property: Description("The path of the file, relative to the script folder.")] string Path,
	[property: Description("The line where the problem starts, counted from 0.")] int Line,
	[property: Description("The character in the line where the problem starts, counted from 0 in UTF-16 code units.")] int Character,
	[property: Description("Error or Warning.")] string Severity,
	[property: Description("The text of the problem.")] string Message,
	[property: Description("The code the checker gave the problem, or nothing.")] string? Code,
	[property: Description("The checker that reported it: a language (such as Lua) or the build.")] string? Source);

/// <summary>The answer of <c>script.check</c>.</summary>
/// <param name="Errors">The number of errors.</param>
/// <param name="Warnings">The number of warnings.</param>
/// <param name="Files">The files.</param>
/// <param name="Problems">The problems.</param>
/// <param name="HasMore">Whether more problems exist than are listed.</param>
/// <param name="HasCompiler">Whether the engine compiles its script.</param>
/// <param name="Message">A sentence that says what the check found.</param>
internal sealed record CheckScriptResult(
	[property: Description("The number of errors of the files checked.")] int Errors,
	[property: Description("The number of warnings of the files checked.")] int Warnings,
	[property: Description("The files named, or, for the whole script, the files that have problems and the open files.")] IReadOnlyList<CheckedFile> Files,
	[property: Description("The problems, errors first, then by file and line.")] IReadOnlyList<CheckedProblem> Problems,
	[property: Description("Whether more problems exist than are listed; raise maxProblems or name fewer files.")] bool HasMore,
	[property: Description("Whether the engine of the project compiles its script. Its compiler runs only with build.start, which saves every modified file first; the problems of the last build are part of this answer.")] bool HasCompiler,
	[property: Description("A sentence that says what the check found.")] string Message);
