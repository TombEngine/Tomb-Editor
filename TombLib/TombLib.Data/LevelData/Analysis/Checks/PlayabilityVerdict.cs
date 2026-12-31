#nullable enable

using System.Collections.Generic;
using TombLib.LevelData.Analysis.Playability;

namespace TombLib.LevelData.Analysis.Checks;

/// <summary>What <see cref="PlayabilityCheck"/> thinks of a level: how far Lara gets by the ways that it knows, and what it tells about that.</summary>
/// <param name="Report">
/// How far she gets. <see cref="PlayabilityReport.Reached"/> can also have places of a later step than <see cref="PlayabilityReport.Steps"/>, which she reaches only on a way that the check cannot judge.
/// </param>
/// <param name="Findings">What the check tells.</param>
public sealed record PlayabilityVerdict(PlayabilityReport Report, IReadOnlyList<LevelFinding> Findings)
{
    /// <summary>
    /// Gets the doors, holes, items, triggers (<see cref="TriggerInstance"/>) and rooms that do not work out and that the check does not tell, because Lara may get there on a way that it cannot judge. When the finish triggers
    /// are among them, it is the first one that stands for all. A room that is all walls until its flip map turns, which the check never tells, is among them too when Lara may get there on such a way.
    /// </summary>
    public IReadOnlySet<object> Doubtful { get; init; } = new HashSet<object>();
}
