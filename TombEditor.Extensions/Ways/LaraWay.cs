using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using TombLib.Extensions;

namespace TombEditor.Extensions;

/// <summary>
/// One move of Lara from a place to another.
/// </summary>
/// <param name="From">The place that she leaves.</param>
/// <param name="To">The place that she gets to, which can be in another room.</param>
/// <param name="Kind">How she moves.</param>
[Experimental(ExperimentalTypes.Ways)]
public sealed record LaraMove(LevelPlace From, LevelPlace To, LaraMoveKind Kind)
{
    /// <summary>Gets how much higher the next place is where the two meet, in units; negative when it is lower.</summary>
    public int Rise { get; init; }

    /// <summary>Gets the jump, or <see langword="null"/> for another kind of move.</summary>
    public LaraJump? Jump { get; init; }
}

/// <summary>
/// How Lara moves. A later version can add some.
/// </summary>
[Experimental(ExperimentalTypes.Ways)]
public enum LaraMoveKind
{
    /// <summary>She walks.</summary>
    Walk,

    /// <summary>She crawls, because it is too low to stand.</summary>
    Crawl,

    /// <summary>She climbs up a ledge.</summary>
    Climb,

    /// <summary>She climbs a climbable wall, up or down.</summary>
    Ladder,

    /// <summary>She lets herself down a ledge without harm.</summary>
    Drop,

    /// <summary>She jumps over a gap.</summary>
    Jump,

    /// <summary>She swims.</summary>
    Swim,

    /// <summary>She goes into water.</summary>
    EnterWater,

    /// <summary>She climbs out of water.</summary>
    LeaveWater
}

/// <summary>
/// A way of Lara.
/// </summary>
/// <param name="IsFound">Whether she gets to the goal.</param>
[Experimental(ExperimentalTypes.Ways)]
public sealed record LaraWay(bool IsFound)
{
    /// <summary>Gets the moves in their order, or an empty list when there is no way or she is there already.</summary>
    public IReadOnlyList<LaraMove> Steps { get; init; } = [];

    /// <summary>Gets the place nearest to the goal that she gets to, or <see langword="null"/> when she gets to the goal.</summary>
    public LevelPlace? Closest { get; init; }

    /// <summary>Gets whether the search was given up because the level is too large, so that there can be a way.</summary>
    public bool IsCutShort { get; init; }
}

/// <summary>
/// What became of the search for a way of Lara.
/// </summary>
/// <param name="Kind">How it ended.</param>
[Experimental(ExperimentalTypes.Ways)]
public sealed record LaraWayOutcome(OutcomeKind Kind) : Outcome(Kind)
{
    /// <summary>Gets the way, or <see langword="null"/> when the search was refused.</summary>
    public LaraWay? Way { get; init; }
}
