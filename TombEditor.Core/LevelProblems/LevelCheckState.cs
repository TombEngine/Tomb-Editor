using System;

namespace TombEditor.LevelProblems;

/// <summary>How far a run of the checks is.</summary>
/// <param name="Check">The check that runs now.</param>
/// <param name="Number">Which one of the checks it is, from 1.</param>
/// <param name="Count">How many checks the run makes.</param>
/// <param name="Progress">How far this check is, in the language of the user, or <see langword="null"/> when it has not said so.</param>
/// <param name="Elapsed">The time since the run began.</param>
public sealed record LevelCheckState(LevelCheckEntry Check, int Number, int Count, string? Progress, TimeSpan Elapsed);

/// <summary>How a run of the checks ended.</summary>
public enum LevelCheckEnd
{
    /// <summary>All checks ran, and the list has what they found.</summary>
    Done,

    /// <summary>The user or the caller stopped it.</summary>
    Stopped,

    /// <summary>The level was changed while the checks ran, so what they found may not be true.</summary>
    Changed,

    /// <summary>It did not begin, because another run goes on.</summary>
    Busy,

    /// <summary>The level was closed.</summary>
    NothingOpen
}
