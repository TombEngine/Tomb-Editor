#nullable enable

using System.Collections.Generic;

namespace TombLib.LevelData.Compilers.Pathfinding.Preview;

/// <summary>A sector of a room where an enemy is or should go.</summary>
/// <param name="Room">The room.</param>
/// <param name="X">The sector on X, in the room.</param>
/// <param name="Z">The sector on Z, in the room.</param>
public sealed record EnemyPlace(Room Room, int X, int Z);

/// <summary>What <see cref="EnemyReach.Find"/> found.</summary>
public enum EnemyReachOutcome
{
    /// <summary>The enemy gets from one place to the other.</summary>
    Reachable,

    /// <summary>
    /// The enemy gets there, but only through a sector with the Box flag, so it does not while that sector is blocked. From TR3 on it is blocked until something opens it, in TR1 and TR2 open until
    /// something closes it.
    /// </summary>
    ReachableThroughBlockable,

    /// <summary>The place of the enemy is in no box, so no enemy can stand there.</summary>
    StartInNoBox,

    /// <summary>The place to reach is in no box, so no enemy can stand there.</summary>
    GoalInNoBox,

    /// <summary>The places are in different zones of the enemy: it cannot get from one to the other.</summary>
    OtherZone,

    /// <summary>
    /// No chain of overlaps that the enemy takes joins the places, though they are in one zone or the enemy does not keep to one. A zone also joins boxes that lie further apart than the enemy
    /// steps, or that only a jump joins.
    /// </summary>
    NotConnected,

    /// <summary>The level has as many boxes as the engine takes, so there are no overlaps and nobody can tell. In the game no enemy finds a way then.</summary>
    BoxLimitReached
}

/// <summary>Whether an enemy gets to a box.</summary>
public enum EnemyBoxAccess
{
    /// <summary>The enemy does not get to the box.</summary>
    None,

    /// <summary>The enemy gets to the box.</summary>
    Free,

    /// <summary>
    /// The enemy gets to the box only through a sector with the Box flag, or the box is one. From TR3 on such a sector is blocked until something opens it, in TR1 and TR2 it is open until something
    /// closes it. The box where the enemy starts is always <see cref="Free"/>.
    /// </summary>
    ThroughBlockable
}

/// <summary>A place with its box and zone.</summary>
/// <param name="Room">The room whose sector was read: the flip room of a base room while the flip maps are on.</param>
/// <param name="X">The sector on X, in the room.</param>
/// <param name="Z">The sector on Z, in the room.</param>
/// <param name="Box">The index of the box of the sector, or <see cref="PathfindingData.NoBox"/>.</param>
/// <param name="Zone">The zone of the box for the enemy, or <see langword="null"/> when the sector is in no box.</param>
/// <param name="Floor">The floor of the box in world units, Y up, or <see langword="null"/> when the sector is in no box.</param>
public sealed record EnemyReachEnd(Room Room, int X, int Z, int Box, int? Zone, int? Floor);

/// <summary>A box of a path, and the step that enters it.</summary>
/// <param name="Box">The index of the box.</param>
/// <param name="Floor">The floor of the box in world units, Y up.</param>
/// <param name="Rise">The floor of the box less the floor of the box before it, in world units: positive up, negative down; 0 for the first box.</param>
/// <param name="Jump">Whether the step is a jump over a gap.</param>
/// <param name="Monkey">Whether the enemy takes the step on a monkey swing, because it is higher or deeper than the enemy steps.</param>
/// <param name="Blockable">Whether the box is a sector with the Box flag, which can be blocked.</param>
public sealed record EnemyStep(int Box, int Floor, int Rise, bool Jump, bool Monkey, bool Blockable);

/// <summary>Whether an enemy at one place gets to another, and how.</summary>
/// <param name="Outcome">What was found.</param>
/// <param name="From">The place of the enemy.</param>
/// <param name="To">The place to reach.</param>
/// <param name="Path">The boxes from the box of the enemy to the box of the goal; empty when the enemy does not get there.</param>
public sealed record EnemyReachResult(EnemyReachOutcome Outcome, EnemyReachEnd From, EnemyReachEnd To, IReadOnlyList<EnemyStep> Path)
{
    /// <summary>Makes a result without a path.</summary>
    /// <param name="outcome">What was found.</param>
    /// <param name="from">The place of the enemy.</param>
    /// <param name="to">The place to reach.</param>
    internal static EnemyReachResult Without(EnemyReachOutcome outcome, EnemyReachEnd from, EnemyReachEnd to)
        => new(outcome, from, to, []);
}

/// <summary>The boxes that an enemy gets to from its place.</summary>
/// <param name="From">The place of the enemy. When it is in no box, the enemy gets nowhere.</param>
/// <param name="Boxes">
/// Whether the enemy gets to each box, by the index of the box. It is <see cref="EnemyBoxAccess.None"/> everywhere when the box limit is reached (<see cref="PathfindingPreview.BoxLimitReached"/>),
/// because nobody can tell then.
/// </param>
public sealed record EnemyReachArea(EnemyReachEnd From, IReadOnlyList<EnemyBoxAccess> Boxes);
