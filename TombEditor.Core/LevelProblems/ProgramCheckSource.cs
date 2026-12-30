using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombEditor.Sessions;
using TombLib.LevelData.Analysis;
using TombLib.LevelData.Analysis.Checks;

namespace TombEditor.LevelProblems;

/// <summary>The checks of the program (<see cref="ILevelCheck"/>). They read the open level itself on a thread of their own, while the user goes on.</summary>
/// <remarks>
/// A check only reads, so it cannot do harm to the level, whatever the user changes meanwhile. The change can do harm to the check: it may see a room that is half changed, so it may find what is not there or throw. The list drops
/// both (<see cref="LevelProblemList"/>). There is no copy of a level that the checks could read instead, and an edit would have to wait for a check that is stopped.
/// </remarks>
/// <param name="session">The level session, whose level is checked.</param>
/// <param name="checks">The checks, in their order.</param>
/// <param name="texts">Writes how far a check is in the language of the user, or <see langword="null"/> to leave it English.</param>
public sealed class ProgramCheckSource(LevelSession session, IEnumerable<ILevelCheck> checks, IFindingTexts? texts = null) : ILevelCheckSource
{
    private readonly ILevelCheck[] _checks = [.. checks];

    /// <inheritdoc/>
    public IReadOnlyList<LevelCheckEntry> Checks { get; } = [.. checks.Select(static check => new LevelCheckEntry(check.Id, check.Name, check.Description))];

    /// <inheritdoc/>
    public Task<IReadOnlyList<LevelFinding>> RunAsync(LevelCheckEntry check, IProgress<string> progress, CancellationToken cancellationToken)
    {
        ILevelCheck run = _checks.Single(item => item.Id == check.Id);

        // A thread of its own can have a lower priority, so that the program stays quick on a computer with few cores.
        return Task.Factory.StartNew(() =>
        {
            Thread.CurrentThread.Priority = ThreadPriority.BelowNormal;

            return LevelChecks.RunOne(session.Level, run, new TextProgress(progress, texts), cancellationToken);
        }, cancellationToken, TaskCreationOptions.LongRunning, TaskScheduler.Default);
    }

    private sealed class TextProgress(IProgress<string> progress, IFindingTexts? texts) : IProgress<FindingText>
    {
        public void Report(FindingText value)
            => progress.Report(texts?.Write(value) ?? value.ToString());
    }
}

/// <summary>Writes the texts of the level checks in the language of the user.</summary>
public interface IFindingTexts
{
    /// <summary>Writes a text.</summary>
    /// <param name="text">The text.</param>
    /// <returns>The text in the language of the user.</returns>
    string Write(FindingText text);
}
