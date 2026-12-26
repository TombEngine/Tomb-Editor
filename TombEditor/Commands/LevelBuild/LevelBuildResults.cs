#nullable enable

using System.Collections.Generic;
using System.ComponentModel;
using TombLib.LevelData.Analysis.Checks;

namespace TombEditor.Commands.LevelBuild;

/// <summary>One line of the log of a compile.</summary>
/// <param name="Line">The number of the line in the log, from 0.</param>
/// <param name="Kind">The kind of the line.</param>
/// <param name="Message">The text of the line.</param>
public sealed record CompileLogEntry(
    [property: Description("The number of the line in the whole log of the compile, from 0, so a line can be found again with level.compile-log.")] int Line,
    [property: Description("The kind of the line: info (a step of the compile or a note), warning (a problem the compile went past: the level was written, but a part of it may be missing or wrong) or error (a problem that stopped the compile or kept it from starting).")] CompileLogKind Kind,
    [property: Description("The text of the line, as the Build level window of the editor shows it, with its line breaks as spaces. Rooms are named by their names and sectors by their X and Z in the room.")] string Message);

/// <summary>The numbers that the compiler gives for a compiled level.</summary>
/// <param name="Boxes">The pathfinding boxes.</param>
/// <param name="Overlaps">The overlaps of the boxes.</param>
/// <param name="ObjectTextures">The object textures.</param>
public sealed record CompileStatistics(
    [property: Description("The number of boxes of the pathfinding of the enemies.")] int Boxes,
    [property: Description("The number of overlaps between the boxes.")] int Overlaps,
    [property: Description("The number of object textures (the texture infos of the faces) of the level.")] int ObjectTextures);

/// <summary>The number of findings of one level check.</summary>
/// <param name="Id">The id of the check.</param>
/// <param name="Description">What the check looks for.</param>
/// <param name="Errors">The number of its findings that are errors.</param>
/// <param name="Warnings">The number of its findings that are warnings.</param>
/// <param name="Information">The number of its findings that are information.</param>
public sealed record LevelCheckSummary(
    [property: Description("The id of the check, which the checks argument of level.check takes.")] string Id,
    [property: Description("What the check looks for.")] string Description,
    [property: Description("The number of findings of the check that are errors, in the whole level.")] int Errors,
    [property: Description("The number of findings of the check that are warnings, in the whole level.")] int Warnings,
    [property: Description("The number of findings of the check that are information, in the whole level: facts that need no change.")] int Information);

/// <summary>What <c>level.compile</c> answers.</summary>
/// <param name="Outcome">How the compile ended.</param>
/// <param name="Compile">The number of the compile in this session of the editor.</param>
/// <param name="OutputFile">The game level file of the level.</param>
/// <param name="ElapsedMilliseconds">How long the compile took.</param>
/// <param name="Statistics">The numbers of the compiled level, or <see langword="null"/> when the compile did not succeed.</param>
/// <param name="Errors">The errors of the compile.</param>
/// <param name="Warnings">The first warnings of the compile.</param>
/// <param name="WarningCount">The number of all the warnings of the compile.</param>
/// <param name="Prepared">What the compile filled in that the level did not have.</param>
/// <param name="LogLines">The number of lines of the whole log.</param>
/// <param name="Checks">The number of findings of each level check.</param>
public sealed record CompileLevelResult(
    [property: Description("How the compile ended: succeeded (the game level file was written), failed (it stopped at an error; the game level file is not replaced), notStarted (the level misses what the compile needs; nothing was written) or cancelled.")] CompileOutcome Outcome,
    [property: Description("The number of this compile in this session of the editor, which level.compile-log answers with the log it reads.")] int Compile,
    [property: Description("The full path of the game level file that the compile writes, or would write, from the game level file path of the level settings; null when a wad or a texture that is not loaded kept the compile from starting before the path was read.")] string? OutputFile,
    [property: Description("How long the compile took, in milliseconds.")] long ElapsedMilliseconds,
    [property: Description("The numbers of the compiled level, or null when the compile did not succeed.")] CompileStatistics? Statistics,
    [property: Description("The errors: why the compile did not start, or the error that stopped it. Empty when it succeeded.")] IReadOnlyList<string> Errors,
    [property: Description("The first warnings of the compile, as many as warningLimit allows, in the order the compiler gave them.")] IReadOnlyList<CompileLogEntry> Warnings,
    [property: Description("The number of all the warnings of the compile; read those past the list with level.compile-log (kinds warning).")] int WarningCount,
    [property: Description("What the compile filled in that the level did not have, as the Build level command of the menu does (the default sound catalog, the sounds, the stock samples, the path of the Tomb Engine executable). These change the level settings, which are saved with the level, as one undo step of the compile that edit.undo-own takes back; empty when nothing was filled in, and then the compile makes no undo step.")] IReadOnlyList<string> Prepared,
    [property: Description("The number of lines of the whole log of the compile (info, warnings and errors), which level.compile-log pages through.")] int LogLines,
    [property: Description("The number of findings of each level check (missing Lara, bad portals, unreachable rooms and the others), run on the level as it was compiled; read the findings with level.check. The compiler does not stop for them.")] IReadOnlyList<LevelCheckSummary> Checks);

/// <summary>What <c>level.play</c> answers: the compile and whether the game started.</summary>
/// <param name="Compile">The answer of the compile, as <c>level.compile</c> gives it.</param>
/// <param name="Started">Whether the game started.</param>
/// <param name="Executable">The full path of the game executable.</param>
/// <param name="Error">Why the game did not start, or <see langword="null"/>.</param>
public sealed record PlayLevelResult(
    [property: Description("The compile, as level.compile answers it; the game starts only when it succeeded.")] CompileLevelResult Compile,
    [property: Description("Whether the game executable was started. The agent cannot see or control the game: what happens in it is for the user to watch.")] bool Started,
    [property: Description("The full path of the game executable from the level settings.")] string Executable,
    [property: Description("Why the game did not start: the compile did not succeed, or the executable could not be run. Null when it started.")] string? Error);

/// <summary>What <c>level.compile-log</c> answers: one page of the lines of the log that match the filters.</summary>
/// <param name="Compile">The number of the compile whose log this is, or <see langword="null"/> when no compile ran.</param>
/// <param name="Outcome">How that compile ended, or <see langword="null"/> when no compile ran.</param>
/// <param name="Lines">The lines of the page.</param>
/// <param name="Total">The number of lines that match the filters.</param>
/// <param name="Offset">The offset of the first line of the page among the matches.</param>
/// <param name="Remaining">The number of matching lines after the page.</param>
/// <param name="Fingerprint">The fingerprint of the values of this answer.</param>
public sealed record CompileLogResult(
    [property: Description("The number of the compile whose log this is, as level.compile answered it, or null when no agent ran level.compile in this session of the editor (the log of a compile of the user from the menu is not kept).")] int? Compile,
    [property: Description("How that compile ended, or null when none ran.")] CompileOutcome? Outcome,
    [property: Description("The lines of this page, in the order of the log.")] IReadOnlyList<CompileLogEntry> Lines,
    [property: Description("The number of lines of the log that match the filters, on all pages.")] int Total,
    [property: Description("The position of the first line of this page among the matches, from 0.")] int Offset,
    [property: Description("The number of matching lines after this page; ask again with a larger offset to read them.")] int Remaining,
    [property: Description("The fingerprint of the values of this answer; it changes when any of them changes.")] string Fingerprint);

/// <summary>A finding of a level check, with the room by its slot.</summary>
/// <param name="Check">The id of the check.</param>
/// <param name="Severity">How bad the problem is.</param>
/// <param name="Room">The slot of the room, or <see langword="null"/> for the level as a whole.</param>
/// <param name="RoomName">The name of the room, or <see langword="null"/>.</param>
/// <param name="X">The sector on X in the room, or <see langword="null"/> for the whole room.</param>
/// <param name="Z">The sector on Z in the room, or <see langword="null"/> for the whole room.</param>
/// <param name="Message">What is wrong.</param>
/// <param name="Suggestion">How to fix it, or <see langword="null"/>.</param>
public sealed record LevelFindingEntry(
    [property: Description("The id of the check that found the problem.")] string Check,
    [property: Description("How bad the problem is: error (the level does not play as built: no start, or the engine skips or misreads part of it), warning (it plays, but probably not as meant; it may be on purpose) or information (a fact worth knowing; nothing has to be done).")] LevelFindingSeverity Severity,
    [property: Description("The slot of the room of the problem, as rooms.list numbers them (a flip room has a slot of its own), or null when the problem concerns the level as a whole.")] int? Room,
    [property: Description("The name of the room, or null for the level as a whole.")] string? RoomName,
    [property: Description("The sector of the problem on X in the room, in sectors from the corner of the room (1024 world units each), or null when it concerns the whole room or the level.")] int? X,
    [property: Description("The sector of the problem on Z in the room, in sectors from the corner of the room, or null when it concerns the whole room or the level.")] int? Z,
    [property: Description("What is wrong, in plain words. A portal is named by its side (floor, ceiling, north wall for positive Z, east wall for positive X) and the sector is the first one of the portal with the problem.")] string Message,
    [property: Description("How to fix it, in plain words, or null when there is nothing to suggest.")] string? Suggestion);

/// <summary>What <c>level.check</c> answers: the checks that ran and one page of their findings.</summary>
/// <param name="Checks">The checks that ran, with their numbers of findings.</param>
/// <param name="Findings">The findings of the page.</param>
/// <param name="Total">The number of findings that match the filters.</param>
/// <param name="Offset">The offset of the first finding of the page among the matches.</param>
/// <param name="Remaining">The number of matching findings after the page.</param>
/// <param name="Fingerprint">The fingerprint of the values of this answer.</param>
public sealed record LevelCheckResult(
    [property: Description("The checks that ran, in their order, each with what it looks for and its numbers of errors, warnings and information in the whole level, whatever the room and severity filters.")] IReadOnlyList<LevelCheckSummary> Checks,
    [property: Description("The findings of this page: the errors before the warnings and the information, each in the order of the checks, the seams last. Empty when the level passes.")] IReadOnlyList<LevelFindingEntry> Findings,
    [property: Description("The number of findings that match the filters, on all pages.")] int Total,
    [property: Description("The position of the first finding of this page among the matches, from 0.")] int Offset,
    [property: Description("The number of matching findings after this page; ask again with a larger offset to read them.")] int Remaining,
    [property: Description("The fingerprint of the values of this answer; it changes when any of them changes.")] string Fingerprint);
