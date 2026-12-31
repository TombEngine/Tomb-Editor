using System;
using System.Collections.Generic;
using System.ComponentModel;

namespace TombIDE.Agent;

/// <summary>The arguments of <c>levels.build</c>.</summary>
/// <param name="Level">The level, or <see langword="null"/> for every level.</param>
/// <param name="Project">The project, or <see langword="null"/> for the project in front.</param>
internal sealed record BuildLevelsArguments(
	[property: Description("The level to build: its name as levels.list lists it, or the full path of its folder. Empty to build every level of the project in the order of the list.")] string? Level = null,
	[property: Description(AgentProjects.ProjectArgument)] string? Project = null);

/// <summary>The arguments of <c>game.readLog</c>.</summary>
/// <param name="File">The log to read.</param>
/// <param name="MaxLines">The most lines to return.</param>
/// <param name="Project">The project, or <see langword="null"/> for the project in front.</param>
internal sealed record ReadGameLogArguments(
	[property: Description("The log to read: its path relative to the engine folder, or its file name, as files lists them. Empty for the log that was written last.")] string? File = null,
	[property: Description("The most lines to return, from the end of the log: 1 to 2000. 200 by default.")] int MaxLines = 200,
	[property: Description(AgentProjects.ProjectArgument)] string? Project = null);

/// <summary>What happened to one level of a build.</summary>
/// <param name="Level">The name of the level.</param>
/// <param name="Prj2File">The <c>.prj2</c> file that was built.</param>
/// <param name="Status">What happened.</param>
/// <param name="Reason">Why the level was not built.</param>
/// <param name="OutputFile">The compiled level.</param>
/// <param name="Message">A sentence about the level.</param>
/// <param name="Warnings">The warnings of the level.</param>
internal sealed record LevelBuildEntry(
	[property: Description("The name of the level, or nothing when the file belongs to no level of the list.")] string? Level,
	[property: Description("The full path of the .prj2 file that was built.")] string Prj2File,
	[property: Description("What happened: Succeeded, Failed, Skipped (not a .prj2 file) or Canceled.")] string Status,
	[property: Description("Why the level was not built, as Tomb Editor names it (NO_WAD, WAD_MISSING, TEXTURE_MISSING, OPEN_FAILED, COMPILE_FAILED and so on), or nothing.")] string? Reason,
	[property: Description("The full path of the compiled level file that the game reads, or nothing.")] string? OutputFile,
	[property: Description("A sentence of Tomb Editor about the level, or nothing.")] string? Message,
	[property: Description("The warnings that the loader and the compiler of Tomb Editor gave for the level.")] IReadOnlyList<string> Warnings);

/// <summary>The answer of <c>levels.build</c>.</summary>
/// <param name="Outcome">How the build ended.</param>
/// <param name="ExitCode">The exit code of Tomb Editor.</param>
/// <param name="Message">What went wrong outside of a level.</param>
/// <param name="Built">The number of levels that were built.</param>
/// <param name="Failed">The number of levels that were not built.</param>
/// <param name="Levels">What happened to each level.</param>
internal sealed record BuildLevelsResult(
	[property: Description("How the build ended: Succeeded (every level was built), LevelsFailed, Canceled (the user canceled it or closed the project), InvalidArguments, StartupFailed, UnexpectedError, Crashed, EditorUnavailable (Tomb Editor is not there) or NothingToBuild.")] string Outcome,
	[property: Description("The exit code of Tomb Editor in its batch mode, or nothing when it did not run.")] int? ExitCode,
	[property: Description("What went wrong when the build did not start or stopped outside of a level, or nothing.")] string? Message,
	[property: Description("The number of levels that were built.")] int Built,
	[property: Description("The number of levels that were not built.")] int Failed,
	[property: Description("What happened to each level that Tomb Editor finished, in the order of the build.")] IReadOnlyList<LevelBuildEntry> Levels);

/// <summary>A problem that the build of the script found.</summary>
/// <param name="Severity">How bad it is.</param>
/// <param name="Message">What is wrong.</param>
/// <param name="File">The file.</param>
/// <param name="Line">The line.</param>
/// <param name="Character">The character in the line.</param>
/// <param name="Code">The code of the problem.</param>
internal sealed record ScriptBuildProblemEntry(
	[property: Description("How bad the problem is: Error, Warning, Information, Hint or None (not said).")] string Severity,
	[property: Description("What is wrong, as the compiler says it.")] string Message,
	[property: Description("The full path of the file of the problem, or nothing when it belongs to the whole script.")] string? File,
	[property: Description("The line of the problem, from 0, or nothing when it has no place in a file.")] int? Line,
	[property: Description("The character of the problem in its line, from 0, or nothing when it has no place in a file.")] int? Character,
	[property: Description("The code of the problem that the compiler gives, or nothing.")] string? Code);

/// <summary>The answer of <c>project.buildScript</c>.</summary>
/// <param name="ProjectFile">The project file.</param>
/// <param name="Outcome">How the build ended.</param>
/// <param name="DurationSeconds">How long it ran.</param>
/// <param name="Errors">The number of errors.</param>
/// <param name="Warnings">The number of warnings.</param>
/// <param name="Problems">The problems.</param>
/// <param name="IsTruncated">Whether problems were left out.</param>
internal sealed record ScriptBuildResult(
	[property: Description("The full path of the .trproj file of the project whose script was built.")] string ProjectFile,
	[property: Description("How the build ended: Succeeded or Failed.")] string Outcome,
	[property: Description("How long the compiler ran, in seconds.")] double DurationSeconds,
	[property: Description("The number of errors that the build found.")] int Errors,
	[property: Description("The number of warnings that the build found.")] int Warnings,
	[property: Description("The problems that the build found, as the Problems list of the Scripting Studio shows them, errors first.")] IReadOnlyList<ScriptBuildProblemEntry> Problems,
	[property: Description("Whether problems were left out because there are more than the answer holds; Errors and Warnings count them all.")] bool IsTruncated);

/// <summary>The answer of <c>game.start</c>.</summary>
/// <param name="Started">Whether the game was started.</param>
/// <param name="Status">What the launch gate said.</param>
/// <param name="Launcher">The program that starts the game.</param>
/// <param name="Arguments">Its arguments.</param>
/// <param name="RunningPrograms">The programs of the project that run already.</param>
/// <param name="StartedUtc">When the game was started.</param>
internal sealed record GameStartResult(
	[property: Description("Whether the game was started now. It is not when a program of the project runs already (status AlreadyRunning): stop it with game.stop first.")] bool Started,
	[property: Description("What the launch gate said: Ready (started) or AlreadyRunning.")] string Status,
	[property: Description("The full path of the program that starts the game (the launcher, or the engine executable).")] string? Launcher,
	[property: Description("The arguments that the program was started with (the debug argument of the engine, when it has one).")] IReadOnlyList<string> Arguments,
	[property: Description("The file names of the programs of the project that were running already (status AlreadyRunning).")] IReadOnlyList<string> RunningPrograms,
	[property: Description("When the game was started, in UTC, or nothing when it was not. game.readLog compares the logs with it.")] DateTime? StartedUtc);

/// <summary>The answer of <c>game.stop</c>.</summary>
/// <param name="Stopped">The programs that were stopped.</param>
/// <param name="Failed">The programs that could not be stopped.</param>
internal sealed record GameStopEntry(
	[property: Description("The file names of the programs that were stopped (the engine, the launcher, a tool of the engine folder); empty when none ran.")] IReadOnlyList<string> Stopped,
	[property: Description("The file names of the programs that could not be stopped, or did not end within 10 seconds.")] IReadOnlyList<string> Failed);

/// <summary>A log of the game.</summary>
/// <param name="File">The path relative to the engine folder.</param>
/// <param name="SizeBytes">The size.</param>
/// <param name="LastWriteUtc">When it was written last.</param>
/// <param name="WrittenSinceStart">Whether it was written since the game was started.</param>
internal sealed record GameLogEntry(
	[property: Description("The path of the log, relative to the engine folder.")] string File,
	[property: Description("The size of the log in bytes.")] long SizeBytes,
	[property: Description("When the log was written last, in UTC.")] DateTime LastWriteUtc,
	[property: Description("Whether the log was written since game.start started the game; nothing when the game was not started by game.start in this TombIDE.")] bool? WrittenSinceStart);

/// <summary>The answer of <c>game.readLog</c>.</summary>
/// <param name="EngineFolder">The engine folder.</param>
/// <param name="IsRunning">Whether a program of the project runs.</param>
/// <param name="StartedUtc">When game.start started the game.</param>
/// <param name="Files">The logs.</param>
/// <param name="ReadFile">The log that was read.</param>
/// <param name="Lines">The last lines of that log.</param>
/// <param name="IsTruncated">Whether lines before them were left out.</param>
internal sealed record GameLogResult(
	[property: Description("The full path of the engine folder, which the paths of the logs are relative to.")] string EngineFolder,
	[property: Description("Whether a program of the project (the game, its launcher) runs now.")] bool IsRunning,
	[property: Description("When game.start last started the game of the project, in UTC, or nothing.")] DateTime? StartedUtc,
	[property: Description("The logs and error dumps of the engine folder, the one written last first; empty when the game wrote none.")] IReadOnlyList<GameLogEntry> Files,
	[property: Description("The log that was read, relative to the engine folder, or nothing when there is none.")] string? ReadFile,
	[property: Description("The last lines of that log, in order.")] IReadOnlyList<string> Lines,
	[property: Description("Whether the log has lines before the ones returned; ask for more with maxLines.")] bool IsTruncated);
