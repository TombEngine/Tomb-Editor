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
/// A new check implements <see cref="ILevelCheck"/> and is added to <see cref="All"/>; the callers of <see cref="Run"/> and <see cref="RunOne"/> list and run it with no other change. The seam check stays the last one: it can find hundreds of places, which would push the other findings out of sight.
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
    /// <param name="cancellation">Stops the run before the next check, or at the next finding of a check that gives them one by one.</param>
    /// <exception cref="OperationCanceledException">The run was cancelled with <paramref name="cancellation"/>.</exception>
    /// <returns>The findings: the errors before the warnings and the information, each of them in the order of the checks, and within a check in the order it found them.</returns>
    public static IReadOnlyList<LevelFinding> Run(Level level, IEnumerable<ILevelCheck>? checks = null, CancellationToken cancellation = default)
    {
        List<LevelFinding> findings = [];

        foreach (ILevelCheck check in checks ?? All)
        {
            cancellation.ThrowIfCancellationRequested();

            try
            {
                findings.AddRange(RunOne(level, check, null, cancellation));
            }
            catch (Exception exception) when (!cancellation.IsCancellationRequested)
            {
                findings.Add(FailureOf(check.Id, exception));
            }
        }

        cancellation.ThrowIfCancellationRequested();

        return InOrder(findings);
    }

    /// <summary>Runs one check on a level to its end, for a caller that does something between two checks.</summary>
    /// <param name="level">The level, which the check reads and does not change.</param>
    /// <param name="check">The check.</param>
    /// <param name="progress">Hears from time to time how far the check is, in words, on any thread; <see langword="null"/> when nobody wants to know.</param>
    /// <param name="cancellation">Stops the check, at its next finding at the latest.</param>
    /// <exception cref="OperationCanceledException">The check was cancelled with <paramref name="cancellation"/>.</exception>
    /// <returns>The findings, in the order in which the check found them. What the check throws goes to the caller (<see cref="FailureOf"/>).</returns>
    public static IReadOnlyList<LevelFinding> RunOne(Level level, ILevelCheck check, IProgress<FindingText>? progress, CancellationToken cancellation)
    {
        List<LevelFinding> found = [];

        foreach (LevelFinding finding in check.Run(level, progress, cancellation))
        {
            cancellation.ThrowIfCancellationRequested();
            found.Add(finding);
        }

        cancellation.ThrowIfCancellationRequested();

        return found;
    }

    /// <summary>Makes the warning that stands for what a check would have found that threw.</summary>
    /// <param name="checkId">The id of the check.</param>
    /// <param name="exception">What it threw.</param>
    /// <returns>The warning. Whoever ignores the failure of one check still hears of the others.</returns>
    public static LevelFinding FailureOf(string checkId, Exception exception)
        => FailureOf(checkId, $"{exception.GetType().Name}: {exception.Message}");

    /// <summary>Makes the warning that stands for what a check would have found that failed.</summary>
    /// <param name="checkId">The id of the check.</param>
    /// <param name="reason">What went wrong.</param>
    /// <returns>The warning. Whoever ignores the failure of one check still hears of the others.</returns>
    public static LevelFinding FailureOf(string checkId, FindingText reason)
        => new(checkId, LevelFindingSeverity.Warning, null, null, s_checkFailed.With(reason), null) { Id = s_checkFailed.Key + "." + checkId };

    /// <summary>Tells whether a finding is the warning that stands for a check that failed (<see cref="FailureOf(string, FindingText)"/>).</summary>
    /// <param name="finding">The finding.</param>
    /// <returns><see langword="true"/> for such a warning.</returns>
    public static bool IsFailure(LevelFinding finding)
        => finding.Id == s_checkFailed.Key + "." + finding.Check;

    /// <summary>Puts the findings of all checks into the order of a list.</summary>
    /// <param name="findings">The findings, in the order of the checks.</param>
    /// <returns>The errors before the warnings and the information, each of them in the order that they had.</returns>
    public static IReadOnlyList<LevelFinding> InOrder(IEnumerable<LevelFinding> findings)
        => [.. findings.OrderBy(static finding => finding.Severity)];
}
