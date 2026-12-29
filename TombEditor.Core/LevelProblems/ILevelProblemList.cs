using System;
using System.Collections.Generic;
using System.Threading;
using TombLib.LevelData.Analysis.Checks;

namespace TombEditor.LevelProblems;

/// <summary>
/// The problems of the level of one level session, as the last run of the checks found them. The checks run only when they are asked to (<see cref="Check"/>), so the list says what the level was like then:
/// <see cref="IsOutdated"/> tells whether the level changed since.
/// </summary>
/// <remarks>The findings can name rooms and objects that are no longer in the level; <see cref="LevelProblemNavigation"/> tells when it cannot go to one.</remarks>
public interface ILevelProblemList
{
    /// <summary>Gets the checks that a run makes, in their order.</summary>
    IReadOnlyList<ILevelCheck> Checks { get; }

    /// <summary>Gets what the last run found, the errors first, or <see langword="null"/> when the level was not checked yet.</summary>
    IReadOnlyList<LevelFinding>? Findings { get; }

    /// <summary>Gets a value that tells whether the level was changed after the last run began. A save is no change, and neither is a message that is ignored.</summary>
    bool IsOutdated { get; }

    /// <summary>
    /// Runs the checks on the calling thread and takes over what they found (<see cref="LevelProblemsChangedMessage"/>, on the UI thread). The caller keeps the user from editing the level meanwhile. A run that is
    /// cancelled leaves the list as it was, and a check that fails takes only its own findings with it.
    /// </summary>
    /// <param name="starting">Hears of each check before it runs.</param>
    /// <param name="cancellation">Stops the run before the next check.</param>
    /// <exception cref="OperationCanceledException">The run was cancelled.</exception>
    void Check(Action<ILevelCheck>? starting = null, CancellationToken cancellation = default);

    /// <summary>Tells whether a problem is ignored. It stays in <see cref="Findings"/>; the views leave it out.</summary>
    /// <param name="finding">The problem.</param>
    /// <returns>How it is ignored, by its room (or by all of its rooms) before the level, or <see langword="null"/> when it is not.</returns>
    IgnoredFinding? FindIgnored(LevelFinding finding);

    /// <summary>
    /// Ignores other messages in the level and in rooms, and marks the level as changed (<see cref="LevelProblemsChangedMessage"/>). The list stays as up to date as it was, because no check looks at this.
    /// The change makes no undo step.
    /// </summary>
    /// <param name="state">What is ignored from now on; a room that it does not name keeps what it has.</param>
    void SetIgnored(IgnoredFindingsState state);
}
