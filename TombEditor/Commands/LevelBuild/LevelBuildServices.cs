#nullable enable

using Nickelony.Toolkit.Commands;
using NLog;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using TombEditor.Composition;
using TombEditor.LevelBuild;
using TombEditor.Statistics;
using TombLib.LevelData;
using TombLib.LevelData.Analysis;
using TombLib.LevelData.Analysis.Checks;
using TombLib.LevelData.Compilers;
using TombLib.Utils;

namespace TombEditor.Commands.LevelBuild;

/// <summary>
/// The cores of the Level build group (<see cref="ILevelBuildServices"/>), and the checks that Build level of the menu runs before its window opens (<see cref="GetBuildRefusal"/>), so an agent
/// and the user compile by the same path: the same checks, <see cref="BuildPreparation"/> and <see cref="LevelCompilation"/>.
/// </summary>
/// <remarks>
/// <para>
/// The compile of an agent runs on the UI thread, and the editor waits for it as it waits for <c>level.open</c>: the menu shows a window that keeps the user from changing the level while the
/// compiler reads it on a worker thread, and an agent command shows none, so the user must not be able to edit the level during the compile. The token of the run stops the compiler between
/// its steps.
/// </para>
/// <para>
/// What the compile fills in that the level does not have (the default sound catalog, the sounds, the stock samples, the path of the Tomb Engine executable) is saved with the level, so it
/// is an undo step, for the user and for an agent.
/// </para>
/// <para>
/// The service keeps the log of the last compile that it ran, for <c>level.compile-log</c>; a compile of the user from the menu shows its log in its window and is not kept.
/// </para>
/// </remarks>
/// <param name="editor">Gives the editor whose level the cores compile and check.</param>
/// <param name="launcher">Starts the game for <c>level.play</c>.</param>
public sealed class LevelBuildServices(EditorAccessor editor, IGameLauncher launcher) : ILevelBuildServices
{
    private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

    private LastCompile? _last;
    private int _compiles;

    /// <summary>
    /// Tells why a level cannot be compiled, with the checks and the words of Build level of the menu: a wad or a texture that is not loaded, a folder of the game level file that does not exist,
    /// or a game level file without an extension.
    /// </summary>
    /// <param name="level">The level.</param>
    /// <param name="fileName">The full path of the game level file from the level settings, which the compile writes, or an empty string when a wad or a texture refuses the compile first.</param>
    /// <returns>The reason, or <see langword="null"/> when the level can be compiled.</returns>
    public static string? GetBuildRefusal(Level level, out string fileName)
    {
        fileName = string.Empty;

        if (!level.Settings.Wads.All(static wad => wad.Wad is not null))
            return "Wads are missing. Can't compile level without wads.";

        if (!level.Settings.Textures.All(static texture => texture.IsAvailable))
            return "Textures are missing. Can't compile level without textures.";

        fileName = level.Settings.MakeAbsolute(level.Settings.GameLevelFilePath);

        if (!Directory.Exists(PathC.GetDirectoryNameTry(fileName)))
            return "Specified folder for level file does not exist.\nPlease specify different folder in level settings.";

        if (string.IsNullOrEmpty(Path.GetExtension(fileName)))
            return "Specified level file name is incorrect.\nPlease add an extension.";

        return null;
    }

    /// <summary>Tells the editor that a compile succeeded, with its numbers, as Build level of the menu does.</summary>
    /// <param name="current">The editor.</param>
    /// <param name="statistics">The numbers that the compiler gave.</param>
    public static void RaiseCompleted(Editor current, CompilerStatistics statistics)
        => current.CompilationCompleted(CountsOf(statistics));

    /// <summary>Tells the statistics of the level that a compile succeeded, with its numbers.</summary>
    /// <param name="level">The statistics of the level.</param>
    /// <param name="numbers">The numbers that the compiler gave.</param>
    public static void RaiseCompleted(ILevelStatistics level, CompilerStatistics numbers)
        => level.CompilationCompleted(CountsOf(numbers));

    private static CompiledLevelCounts CountsOf(CompilerStatistics numbers)
        => new(numbers.BoxCount, numbers.OverlapCount, numbers.ObjectTextureCount);

    /// <inheritdoc />
    public CompileLevelResult Compile(CompileLevelArguments arguments, CancellationToken cancellationToken)
        => Compile(arguments, null, cancellationToken);

    // The compile of level.compile and level.play: a fast mode, when given, is set for the compiler alone, after the level settings were filled in.
    private CompileLevelResult Compile(CompileLevelArguments arguments, bool? fastMode, CancellationToken cancellationToken)
    {
        if (arguments.WarningLimit is < 0 or > CompileLevelArguments.MaxWarningLimit)
            throw new CommandInvalidArgumentsException($"The warning limit is {arguments.WarningLimit}; it must be from 0 to {CompileLevelArguments.MaxWarningLimit}.");

        Editor current = editor.Current;
        Level level = current.Level;
        var log = new CompileLog();
        var watch = Stopwatch.StartNew();
        string[] prepared = [];
        CompilerStatistics? statistics = null;
        CompileOutcome outcome;

        string? refusal = GetBuildRefusal(level, out string fileName);
        string? outputFile = fileName.Length > 0 ? fileName : null;

        if (refusal is not null)
        {
            log.ReportError(refusal);
            outcome = CompileOutcome.NotStarted;
        }
        else
        {
            prepared = Prepare(current);

            foreach (string line in prepared)
                log.ReportInfo(line);

            (outcome, statistics) = Run(current, level, fileName, log, fastMode, cancellationToken);
        }

        watch.Stop();

        IReadOnlyList<CompileLogEntry> entries = log.Entries;
        CompileLogEntry[] warnings = [.. entries.Where(static entry => entry.Kind == CompileLogKind.Warning)];
        int number = ++_compiles;

        _last = new LastCompile(number, outcome, entries);

        return new CompileLevelResult(
            outcome,
            number,
            outputFile,
            watch.ElapsedMilliseconds,
            statistics is null ? null : new CompileStatistics(statistics.BoxCount, statistics.OverlapCount, statistics.ObjectTextureCount),
            [.. entries.Where(static entry => entry.Kind == CompileLogKind.Error).Select(static entry => entry.Message)],
            [.. warnings.Take(arguments.WarningLimit)],
            warnings.Length,
            prepared,
            entries.Count,
            Summarize(LevelChecks.All, LevelChecks.Run(level)));
    }

    /// <inheritdoc />
    public PlayLevelResult Play(PlayLevelArguments arguments, CancellationToken cancellationToken)
    {
        Level level = editor.Current.Level;
        LevelSettings settings = level.Settings;

        if (!LaraStart.IsPlayable(level))
            throw new CommandRefusedException("No Lara found. Place Lara to play level.", PopupType.Error);

        if (string.IsNullOrWhiteSpace(settings.GameExecutableFilePath))
            throw new CommandRefusedException("The level settings name no game executable; set gameExecutableFilePath with levelSettings.edit first.", PopupType.Error);

        string executable = settings.MakeAbsolute(settings.GameExecutableFilePath);

        if (!File.Exists(executable))
            throw new CommandRefusedException($"The game executable '{executable}' does not exist; set gameExecutableFilePath with levelSettings.edit.", PopupType.Error);

        // The fast mode is set for this compile only, as Build and play preview of the menu does.
        CompileLevelResult compile = Compile(new CompileLevelArguments(arguments.WarningLimit), arguments.Preview, cancellationToken);

        // The compile may have filled in the path of the executable (the layout of newer Tomb Engine folders), so the answer names the one that is started.
        LevelSettings compiled = level.Settings;

        executable = compiled.MakeAbsolute(compiled.GameExecutableFilePath);

        if (compile.Outcome != CompileOutcome.Succeeded)
            return new PlayLevelResult(compile, false, executable, "The compile did not succeed, so the game was not started; its errors are in the compile.");

        string? error = launcher.Launch(compiled);

        return new PlayLevelResult(compile, error is null, executable, error);
    }

    /// <inheritdoc />
    public CompileLogResult ReadLog(CompileLogArguments arguments)
    {
        CompileLogEntry[] matches = _last is null ? [] : [.. _last.Entries.Where(entry => Matches(entry, arguments))];
        (IReadOnlyList<CompileLogEntry> page, int remaining) = AnswerPage.Take(matches, arguments.Offset, arguments.Limit, CompileLogArguments.MaxLimit);

        var result = new CompileLogResult(_last?.Number, _last?.Outcome, page, matches.Length, arguments.Offset, remaining, string.Empty);

        return result with { Fingerprint = QueryFingerprint.Of(result) };
    }

    /// <inheritdoc />
    public LevelCheckResult Check(LevelCheckArguments arguments)
    {
        // The page is checked before the checks run, so a refused call does not pay for them.
        AnswerPage.Check(arguments.Offset, arguments.Limit);

        Level level = editor.Current.Level;
        Room? room = arguments.Room is int slot ? RoomLookup.Get(level, slot) : null;
        IReadOnlyList<ILevelCheck> checks = arguments.Checks is { Count: > 0 } ids ? [.. ids.Select(FindCheck)] : LevelChecks.All;
        IReadOnlyList<LevelFinding> findings = LevelChecks.Run(level, checks);

        LevelFindingEntry[] matches = [.. findings
            .Where(finding => (room is null || finding.Room == room) && (arguments.Severity is null || finding.Severity == arguments.Severity))
            .Select(finding => Entry(level, finding))];
        (IReadOnlyList<LevelFindingEntry> page, int remaining) = AnswerPage.Take(matches, arguments.Offset, arguments.Limit);

        var result = new LevelCheckResult(Summarize(checks, findings), page, matches.Length, arguments.Offset, remaining, string.Empty);

        return result with { Fingerprint = QueryFingerprint.Of(result) };
    }

    /// <summary>
    /// Fills in what the level needs to be compiled and does not have, as an undo step of the run, for Build level of the menu and for an agent: the settings are filled in on a copy,
    /// which replaces them only when something was filled in.
    /// </summary>
    /// <param name="current">The editor.</param>
    /// <returns>What was filled in, one line each.</returns>
    /// <exception cref="CommandRefusedException">A resource of the level is still being reloaded.</exception>
    internal static string[] Prepare(Editor current)
        => Prepare(current.Level, current.UndoManager);

    /// <summary>
    /// Fills in what the level needs to be compiled and does not have, as an undo step of the run, for Build level of the menu and for an agent: the settings are filled in on a copy,
    /// which replaces them only when something was filled in.
    /// </summary>
    /// <param name="level">The level.</param>
    /// <param name="history">The undo history of the level.</param>
    /// <returns>What was filled in, one line each.</returns>
    /// <exception cref="CommandRefusedException">A resource of the level is still being reloaded.</exception>
    internal static string[] Prepare(Level level, EditorUndoManager history)
    {
        LevelSettings filled = level.Settings.Clone();
        string[] prepared = [.. BuildPreparation.FillIn(filled, level)];

        if (prepared.Length > 0)
        {
            CommandResources.EnsureNoChangePending(history);
            history.UpdateLevelSettingsWithUndo(filled);
        }

        return prepared;
    }

    // The compile of Build level of the menu, with the words of its window for an error: the message of the exception and of its inner exception. A fast mode, when given, holds for the
    // compiler alone.
    private static (CompileOutcome Outcome, CompilerStatistics? Statistics) Run(Editor current, Level level, string fileName, CompileLog log, bool? fastMode, CancellationToken cancellationToken)
    {
        LevelSettings settings = level.Settings;
        bool keptFastMode = settings.FastMode;

        settings.FastMode = fastMode ?? keptFastMode;

        try
        {
            CompilerStatistics statistics = LevelCompilation.Compile(level, fileName, log, cancellationToken);
            RaiseCompleted(current, statistics);

            return (CompileOutcome.Succeeded, statistics);
        }
        catch (OperationCanceledException)
        {
            log.ReportError("The compile was cancelled.");

            return (CompileOutcome.Cancelled, null);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            s_logger.Error(exception, "The level compile of an agent failed.");

            string message = exception.Message;

            if (exception.InnerException is not null)
                message += " : " + exception.InnerException.Message;

            log.ReportError(message);

            return (CompileOutcome.Failed, null);
        }
        finally
        {
            settings.FastMode = keptFastMode;

            // Compacts the memory of the compiler, as Build level of the menu does.
            GC.Collect();
        }
    }

    private static ILevelCheck FindCheck(string id)
    {
        return LevelChecks.Find(id)
            ?? throw new CommandInvalidArgumentsException($"There is no level check '{id}'. The checks are: {string.Join(", ", LevelChecks.All.Select(static check => check.Id))}.");
    }

    private static LevelCheckSummary[] Summarize(IEnumerable<ILevelCheck> checks, IReadOnlyList<LevelFinding> findings)
    {
        return [.. checks.Select(check => new LevelCheckSummary(
            check.Id,
            check.Description,
            findings.Count(finding => finding.Check == check.Id && finding.Severity == LevelFindingSeverity.Error),
            findings.Count(finding => finding.Check == check.Id && finding.Severity == LevelFindingSeverity.Warning)))];
    }

    private static LevelFindingEntry Entry(Level level, LevelFinding finding)
    {
        int slot = finding.Room is { } room ? Array.IndexOf(level.Rooms, room) : -1;

        return new LevelFindingEntry(
            finding.Check,
            finding.Severity,
            slot >= 0 ? slot : null,
            finding.Room?.Name,
            finding.Sector?.X,
            finding.Sector?.Y,
            finding.Message,
            finding.Suggestion);
    }

    private static bool Matches(CompileLogEntry entry, CompileLogArguments arguments)
    {
        if (arguments.Kinds is { Count: > 0 } kinds && !kinds.Contains(entry.Kind))
            return false;

        return string.IsNullOrEmpty(arguments.Contains) || entry.Message.Contains(arguments.Contains, StringComparison.OrdinalIgnoreCase);
    }

    // The log of the last compile, which level.compile-log reads.
    private sealed record LastCompile(int Number, CompileOutcome Outcome, IReadOnlyList<CompileLogEntry> Entries);
}
