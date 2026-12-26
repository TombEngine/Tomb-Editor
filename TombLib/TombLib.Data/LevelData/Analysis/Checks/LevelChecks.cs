#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;

namespace TombLib.LevelData.Analysis.Checks;

/// <summary>
/// The checks of a level: the list of every check (<see cref="All"/>) and the run of some or all of them.
/// </summary>
/// <remarks>
/// A new check implements <see cref="ILevelCheck"/> and is added to <see cref="All"/>; the callers of <see cref="Run"/> (the agent commands of the editor among them) list and run it with
/// no other change. The seam check stays the last one: it can find hundreds of places, which would push the other findings out of sight.
/// </remarks>
public static class LevelChecks
{
    /// <summary>Gets every check, in the order in which they run.</summary>
    public static IReadOnlyList<ILevelCheck> All { get; } =
    [
        new LaraCheck(),
        new PortalCheck(),
        new ReachabilityCheck(),
        new MissingObjectCheck(),
        new SleepingObjectsCheck(),
        new PlacementCheck(),
        new StaticMeshCheck(),
        new SoundCheck(),
        new TriggerCheck(),
        new WholeClicksCheck(),
        new DiagonalStepsCheck(),
        new ThinStepsCheck(),
        new PoolEdgeCheck(),
        new FlipRoomsCheck(),
        new UntexturedCheck(),
        new PlayabilityCheck(),
        new SeamLevelCheck()
    ];

    /// <summary>Finds a check by its id.</summary>
    /// <param name="id">The id, compared without regard to case.</param>
    /// <returns>The check, or <see langword="null"/> when no check has the id.</returns>
    public static ILevelCheck? Find(string id)
        => All.FirstOrDefault(check => string.Equals(check.Id, id, StringComparison.OrdinalIgnoreCase));

    /// <summary>Runs checks on a level.</summary>
    /// <param name="level">The level, which the checks read and do not change.</param>
    /// <param name="checks">The checks to run, or <see langword="null"/> for every check of <see cref="All"/>.</param>
    /// <returns>The findings: the errors before the warnings and the information, each of them in the order of the checks, and within a check in the order it found them.</returns>
    public static IReadOnlyList<LevelFinding> Run(Level level, IEnumerable<ILevelCheck>? checks = null)
        => [.. (checks ?? All).SelectMany(check => check.Run(level)).OrderBy(static finding => finding.Severity)];
}
