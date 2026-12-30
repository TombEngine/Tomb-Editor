using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using TombLib.Extensions;

namespace TombEditor.Extensions;

/// <summary>
/// The way of an enemy, or why there is none.
/// </summary>
/// <param name="End">How the search ended.</param>
[Experimental(ExperimentalTypes.Ways)]
public sealed record EnemyWay(EnemyWayEnd End)
{
    /// <summary>Gets the boxes from that of the enemy to that of the goal, or an empty list when there is no way.</summary>
    public IReadOnlyList<EnemyWayStep> Steps { get; init; } = [];
}

/// <summary>
/// How the search for a way ended. A later version can add some.
/// </summary>
[Experimental(ExperimentalTypes.Ways)]
public enum EnemyWayEnd
{
    /// <summary>The enemy gets there.</summary>
    Free,

    /// <summary>The enemy gets there only through a sector with the Box flag, so it does not while that one is closed.</summary>
    ThroughBlockable,

    /// <summary>The start is in no box, so no enemy can be there.</summary>
    StartOutside,

    /// <summary>The goal is in no box, so no enemy can be there.</summary>
    GoalOutside,

    /// <summary>The goal is in another zone, which the enemy never gets to.</summary>
    OtherZone,

    /// <summary>No steps that the enemy can take lead to the goal.</summary>
    NotConnected
}

/// <summary>
/// A box on the way of an enemy.
/// </summary>
/// <param name="Box">The number of the box.</param>
/// <param name="Rise">How much higher its floor is than that of the box before, in units; 0 for the first one.</param>
[Experimental(ExperimentalTypes.Ways)]
public sealed record EnemyWayStep(int Box, int Rise)
{
    /// <summary>Gets whether the enemy jumps into it.</summary>
    public bool IsJump { get; init; }

    /// <summary>Gets whether the enemy gets into it on a monkey swing.</summary>
    public bool IsMonkeySwing { get; init; }

    /// <summary>Gets whether something can close it.</summary>
    public bool IsBlockable { get; init; }
}

/// <summary>
/// The boxes that an enemy gets to.
/// </summary>
/// <param name="Boxes">The boxes that the numbers belong to.</param>
/// <param name="Start">The number of the box where the enemy starts, which is among those of <paramref name="Free"/>.</param>
/// <param name="Free">The numbers of the boxes that it gets to.</param>
/// <param name="ThroughBlockable">The numbers of the boxes that it gets to only through a sector with the Box flag, and of those sectors.</param>
[Experimental(ExperimentalTypes.Ways)]
public sealed record EnemyReach(EnemyBoxes Boxes, int Start, IReadOnlyList<int> Free, IReadOnlyList<int> ThroughBlockable);

/// <summary>
/// What became of the search for the way of an enemy.
/// </summary>
/// <param name="Kind">How it ended.</param>
[Experimental(ExperimentalTypes.Ways)]
public sealed record EnemyWayOutcome(OutcomeKind Kind) : Outcome(Kind)
{
    /// <summary>Gets the way, or <see langword="null"/> when the search was refused.</summary>
    public EnemyWay? Way { get; init; }

    /// <summary>Gets the boxes that the numbers in the way belong to, or <see langword="null"/> when the search was refused.</summary>
    public EnemyBoxes? Boxes { get; init; }
}

/// <summary>
/// What became of the search for everything that an enemy gets to.
/// </summary>
/// <param name="Kind">How it ended.</param>
[Experimental(ExperimentalTypes.Ways)]
public sealed record EnemyReachOutcome(OutcomeKind Kind) : Outcome(Kind)
{
    /// <summary>Gets the boxes, or <see langword="null"/> when the search was refused.</summary>
    public EnemyReach? Reach { get; init; }
}
