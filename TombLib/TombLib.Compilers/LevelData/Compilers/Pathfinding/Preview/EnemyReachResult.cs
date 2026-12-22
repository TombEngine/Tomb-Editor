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
    /// <summary>The enemy can get from one place to the other: they are in one zone of the enemy, or a chain of overlaps joins them where the engine searches every box.</summary>
    Reachable,

    /// <summary>The place of the enemy is in no box, so no enemy can stand there.</summary>
    StartInNoBox,

    /// <summary>The place to reach is in no box, so no enemy can stand there.</summary>
    GoalInNoBox,

    /// <summary>The places are in different zones of the enemy: it cannot get from one to the other.</summary>
    OtherZone,

    /// <summary>The engine searches every box for the enemy, and no chain of the overlaps it takes joins the places.</summary>
    NotConnected
}

/// <summary>A place with its box and zone.</summary>
/// <param name="Room">The room whose sector was read: the flip room of a base room while the flip maps are on.</param>
/// <param name="X">The sector on X, in the room.</param>
/// <param name="Z">The sector on Z, in the room.</param>
/// <param name="Box">The index of the box of the sector, or <see cref="PathfindingData.NoBox"/>.</param>
/// <param name="Zone">The zone of the box for the kind of enemy, or <see langword="null"/> when the sector is in no box.</param>
/// <param name="Floor">The floor of the box in world units, Y up, or <see langword="null"/> when the sector is in no box.</param>
public sealed record EnemyReachEnd(Room Room, int X, int Z, int Box, int? Zone, int? Floor);

/// <summary>A box of a path, and the step that enters it.</summary>
/// <param name="Box">The index of the box.</param>
/// <param name="Data">The box.</param>
/// <param name="Floor">The floor of the box in world units, Y up.</param>
/// <param name="Rise">The floor of the box less the floor of the box before it, in world units: positive up, negative down; 0 for the first box.</param>
/// <param name="Jump">Whether the step is a jump over a gap.</param>
/// <param name="Monkey">Whether the step counts as a monkey swing.</param>
public sealed record EnemyStep(int Box, PathfindingBox Data, int Floor, int Rise, bool Jump, bool Monkey);

/// <summary>Whether an enemy at one place can reach another, and how.</summary>
/// <param name="Search">How the engine searches for the kind of enemy: by its zone, or over every box.</param>
/// <param name="Outcome">What was found.</param>
/// <param name="From">The place of the enemy.</param>
/// <param name="To">The place to reach.</param>
/// <param name="Path">The boxes from the box of the enemy to the box of the goal, at most <see cref="EnemyReach.MaxPathBoxes"/>; empty when the enemy does not reach the goal.</param>
/// <param name="PathLeft">The number of boxes of the path after the ones listed.</param>
/// <param name="PathKeepsToZoneRule">
/// Whether every step of the path passes the rule the zone was built with; otherwise the path only keeps to the boxes of the zone. <see langword="null"/>
/// when the engine searches every box, so the zone does not apply.
/// </param>
/// <param name="MaxRise">The highest step up of the path, in world units.</param>
/// <param name="MaxDrop">The deepest step down of the path, in world units, as a positive number.</param>
/// <param name="Jumps">The number of jumps of the path.</param>
/// <param name="MonkeySwings">The number of steps of the path that count as monkey swings.</param>
public sealed record EnemyReachResult(
    EnemySearch Search,
    EnemyReachOutcome Outcome,
    EnemyReachEnd From,
    EnemyReachEnd To,
    IReadOnlyList<EnemyStep> Path,
    int PathLeft,
    bool? PathKeepsToZoneRule,
    int MaxRise,
    int MaxDrop,
    int Jumps,
    int MonkeySwings)
{
    /// <summary>Makes an answer without a path.</summary>
    /// <param name="search">How the engine searches for the kind of enemy.</param>
    /// <param name="outcome">What was found.</param>
    /// <param name="from">The place of the enemy.</param>
    /// <param name="to">The place to reach.</param>
    internal static EnemyReachResult Without(EnemySearch search, EnemyReachOutcome outcome, EnemyReachEnd from, EnemyReachEnd to)
        => new(search, outcome, from, to, [], 0, search == EnemySearch.EveryBox ? null : false, 0, 0, 0, 0);
}
