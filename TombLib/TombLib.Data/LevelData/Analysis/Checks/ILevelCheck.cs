#nullable enable

using System.Collections.Generic;

namespace TombLib.LevelData.Analysis.Checks;

/// <summary>
/// A check of a level that finds problems before the level is compiled or played. A check only reads the level, and its findings name the room and the sector of each problem.
/// </summary>
/// <remarks>A new check is added to the list of <see cref="LevelChecks.All"/>.</remarks>
public interface ILevelCheck
{
    /// <summary>Gets the id of the check: one lowercase word, unique among the checks, which callers filter by.</summary>
    string Id { get; }

    /// <summary>Gets what the check looks for, in plain words, for the user and for an agent that chooses the checks to run.</summary>
    string Description { get; }

    /// <summary>Runs the check.</summary>
    /// <param name="level">The level, which the check reads and does not change.</param>
    /// <returns>The findings, each with <see cref="LevelFinding.Check"/> set to <see cref="Id"/>; empty when the level passes.</returns>
    IEnumerable<LevelFinding> Run(Level level);
}
