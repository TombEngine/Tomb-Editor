#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

namespace TombLib.LevelData.Analysis.Checks;

/// <summary>
/// The checks of a level: the list of every check (<see cref="All"/>) and the run of some or all of them.
/// </summary>
/// <remarks>
/// A new check implements <see cref="ILevelCheck"/> and is added to <see cref="All"/>; the callers of <see cref="Run"/> list and run it with no other change. The seam check stays the last one: it can find hundreds of places, which would push the other findings out of sight.
/// </remarks>
public static class LevelChecks
{
    private static readonly FindingFormat s_checkFailed = new("CheckFailed", "This check failed, so its problems are not in the list: {0}");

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
        new UselessVolumesCheck(),
        new WholeClicksCheck(),
        new DiagonalStepsCheck(),
        new BentSurfacesCheck(),
        new ThinStepsCheck(),
        new PoolEdgeCheck(),
        new FlipRoomsCheck(),
        new UntexturedCheck(),
        new AddedFacesCheck(),
        new PlayabilityCheck(),
        new SeamLevelCheck()
    ];

    /// <summary>Finds a check by its id.</summary>
    /// <param name="id">The id, compared without regard to case.</param>
    /// <returns>The check, or <see langword="null"/> when no check has the id.</returns>
    public static ILevelCheck? Find(string id)
        => All.FirstOrDefault(check => string.Equals(check.Id, id, StringComparison.OrdinalIgnoreCase));

    /// <summary>Runs checks on a level. A check that throws does not end the run: a warning stands for what it would have found.</summary>
    /// <param name="level">The level, which the checks read and do not change.</param>
    /// <param name="checks">The checks to run, or <see langword="null"/> for every check of <see cref="All"/>.</param>
    /// <param name="starting">Hears of each check before it runs, for a display of the progress.</param>
    /// <param name="cancellation">Stops the run before the next check, or at the next finding of a check that gives them one by one.</param>
    /// <exception cref="OperationCanceledException">The run was cancelled with <paramref name="cancellation"/>.</exception>
    /// <returns>The findings: the errors before the warnings and the information, each of them in the order of the checks, and within a check in the order it found them.</returns>
    public static IReadOnlyList<LevelFinding> Run(Level level, IEnumerable<ILevelCheck>? checks = null, Action<ILevelCheck>? starting = null, CancellationToken cancellation = default)
    {
        List<LevelFinding> findings = [];

        foreach (ILevelCheck check in checks ?? All)
        {
            cancellation.ThrowIfCancellationRequested();
            starting?.Invoke(check);

            try
            {
                List<LevelFinding> found = [];

                foreach (LevelFinding finding in check.Run(level))
                {
                    cancellation.ThrowIfCancellationRequested();
                    found.Add(finding);
                }

                findings.AddRange(found);
            }
            catch (Exception exception) when (!cancellation.IsCancellationRequested)
            {
                findings.Add(new LevelFinding(check.Id, LevelFindingSeverity.Warning, null, null, s_checkFailed.With($"{exception.GetType().Name}: {exception.Message}"), null)
                {
                    // Whoever ignores the failure of one check still hears of the others.
                    Id = s_checkFailed.Key + "." + check.Id
                });
            }
        }

        cancellation.ThrowIfCancellationRequested();

        return [.. findings.OrderBy(static finding => finding.Severity)];
    }
}
