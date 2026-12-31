using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using TombLib.LevelData.Analysis.Checks;

namespace TombEditor.LevelProblems;

/// <summary>
/// The problems of the level of one level session, as the last run of the checks found them. The checks run only when they are asked to (<see cref="CheckAsync"/>), so the list says what the level was like then:
/// <see cref="IsOutdated"/> tells whether the level changed since.
/// </summary>
/// <remarks>
/// The findings can name rooms and objects that are no longer in the level; <see cref="LevelProblemNavigation"/> tells when it cannot go to one. Every member belongs to the UI thread, but for <see cref="CheckAsync"/>.
/// </remarks>
public interface ILevelProblemList
{
    /// <summary>Gets the checks that a run makes, in their order.</summary>
    IReadOnlyList<LevelCheckEntry> Checks { get; }

    /// <summary>Gets what the last run that came to its end found, the errors first, or <see langword="null"/> when the level was not checked yet.</summary>
    IReadOnlyList<LevelFinding>? Findings { get; }

    /// <summary>Gets a value that tells whether the level was changed after the run of <see cref="Findings"/> began. A save is no change, and neither is a message that is ignored.</summary>
    bool IsOutdated { get; }

    /// <summary>Gets how far the checks are that run now, or <see langword="null"/> when none do. Only the begin and the end of a run are announced (<see cref="LevelProblemsChangedMessage"/>), so a view asks again from time to time.</summary>
    LevelCheckState? Running { get; }

    /// <summary>Gets how the last run ended, or <see langword="null"/> while one goes on and before the first one.</summary>
    LevelCheckEnd? LastEnd { get; }

    /// <summary>
    /// Runs the checks in the background, while the user goes on, and takes over what they found when all of them have ended. A change of the level stops the run, and so does the end of the session. A run that is stopped leaves
    /// the findings as they were, and a check that fails takes only its own findings with it.
    /// </summary>
    /// <param name="cancellationToken">Stops the run.</param>
    /// <returns>How the run ended. The task never fails.</returns>
    Task<LevelCheckEnd> CheckAsync(CancellationToken cancellationToken = default);

    /// <summary>Stops the run, if one goes on.</summary>
    void Stop();

    /// <summary>Tells whether a problem is ignored. It stays in <see cref="Findings"/>; the views leave it out.</summary>
    /// <param name="finding">The problem.</param>
    /// <returns>How it is ignored, by its room (or by all of its rooms) before the level, or <see langword="null"/> when it is not.</returns>
    IgnoredFinding? FindIgnored(LevelFinding finding);

    /// <summary>
    /// Ignores other messages in the level and in rooms, and marks the level as changed (<see cref="LevelProblemsChangedMessage"/>). The list stays as up to date as it was, because no check looks at this.
    /// The change makes no undo step. A run of the checks goes on.
    /// </summary>
    /// <param name="state">What is ignored from now on; a room that it does not name keeps what it has.</param>
    void SetIgnored(IgnoredFindingsState state);
}
