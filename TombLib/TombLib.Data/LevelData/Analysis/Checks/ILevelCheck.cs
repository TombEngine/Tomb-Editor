#nullable enable

using System;
using System.Collections.Generic;
using System.Threading;

namespace TombLib.LevelData.Analysis.Checks;

/// <summary>
/// A check of a level that finds problems before the level is compiled or played. A check only reads the level, and its findings name the room and the sector of each problem.
/// </summary>
/// <remarks>A new check is added to the list of <see cref="LevelChecks.All"/>.</remarks>
public interface ILevelCheck
{
    /// <summary>Gets the id of the check: one lowercase word, unique among the checks, which callers filter by.</summary>
    string Id { get; }

    /// <summary>Gets the name of the check, a few words for a list to choose from.</summary>
    FindingText Name { get; }

    /// <summary>Gets what the check looks for, in plain words.</summary>
    FindingText Description { get; }

    /// <summary>Runs the check.</summary>
    /// <param name="level">The level, which the check reads and does not change.</param>
    /// <returns>The findings, each with <see cref="LevelFinding.Check"/> set to <see cref="Id"/>; empty when the level passes.</returns>
    IEnumerable<LevelFinding> Run(Level level);

    /// <summary>Runs the check so that it can be stopped and tells how far it is. A check that takes long stops on its own; any other one is stopped at its next finding and tells nothing.</summary>
    /// <param name="level">The level, which the check reads and does not change.</param>
    /// <param name="progress">Hears from time to time how far the check is, in words, on any thread; <see langword="null"/> when nobody wants to know.</param>
    /// <param name="cancellation">Stops the check.</param>
    /// <exception cref="OperationCanceledException">The check was cancelled with <paramref name="cancellation"/>.</exception>
    /// <returns>The findings of <see cref="Run(Level)"/>.</returns>
    IEnumerable<LevelFinding> Run(Level level, IProgress<FindingText>? progress, CancellationToken cancellation)
        => Run(level);
}
