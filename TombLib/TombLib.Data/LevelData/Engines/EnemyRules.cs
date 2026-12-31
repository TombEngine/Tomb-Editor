#nullable enable

using System.Collections.Frozen;
using System.Collections.Generic;

namespace TombLib.LevelData.Engines;

/// <summary>
/// How the enemies of an engine find their way: what joins the pathfinding boxes that the level compilers build, and which of the zones, the groups of joined boxes, an enemy searches. The sources
/// in the engines are named in docs/pathfinding.md.
/// </summary>
public sealed record EnemyRules
{
    /// <summary>Gets a value indicating whether the monkey swings of the sectors count when boxes are joined.</summary>
    public required bool UsesMonkeySwings { get; init; }

    /// <summary>Gets a value indicating whether two boxes are joined by a jump over a gap.</summary>
    public required bool UsesJumps { get; init; }

    /// <summary>Gets a value indicating whether a floor too steep to walk on can make a box of its own, which only flyers enter. Without it such a floor is never marked as steep.</summary>
    public required bool HasSlopeBoxes { get; init; }

    /// <summary>
    /// Gets a value indicating whether the enemies that swim and those that also leave the water have zones of their own. Without them there is one zone for crocodiles instead, and the enemies that
    /// swim go with the flyers.
    /// </summary>
    public required bool HasWaterZones { get; init; }

    /// <summary>
    /// Gets a value indicating whether the engine picks the ground zone by the kind of the enemy. Otherwise it picks the zone by how high the enemy steps, and then no enemy searches the zone of the
    /// crocodiles, because none steps three clicks.
    /// </summary>
    public required bool PicksZoneByKind { get; init; }

    /// <summary>Gets a value indicating whether an enemy searches the human zone. TR1 gives its climbers the basic zone.</summary>
    public required bool ReadsHumanZone { get; init; }

    /// <summary>Gets a value indicating whether flyers search every box of the level instead of their zone.</summary>
    public required bool FlyersSearchEveryBox { get; init; }

    /// <summary>
    /// Gets a value indicating whether a sector with the Box flag is blocked from the start of the level, until something opens it. In the other engines it is open until something closes it.
    /// </summary>
    public required bool BoxFlagBlocksFromStart { get; init; }

    /// <summary>
    /// Gets how far above the feet of an enemy the engine looks for its room, in world units; the enemy starts its search in the box of that room. TR1 to TR3 look two clicks up, so that an enemy in
    /// water of one click counts as one in the dry room above (TRX <c>Creature_Animate</c>, <c>game/creature/common.c</c>; it is the source for these three). TR4 and TR5 look 32 units up
    /// (<c>CreatureAnimation</c>, <c>game/box.cpp</c>). TombEngine looks at the middle of the body, which the editor does not know, so its value stands for anything above the feet.
    /// </summary>
    public required int RoomLookupHeight { get; init; }

    /// <summary>
    /// Gets <see cref="RoomLookupHeight"/> for an enemy that swims, also for one that only does so at times (<see cref="EnemyHabitat.Water"/>, <see cref="EnemyHabitat.LandAndWater"/>). TR1 to TR3 look
    /// at its position itself.
    /// </summary>
    public required int RoomLookupHeightOfSwimmers { get; init; }

    /// <summary>
    /// Gets how the enemies move, by their slot. Only what the source of the engine says is here: a slot that is not in the table is no enemy, or one of <see cref="EnemiesNotKnown"/>.
    /// </summary>
    public required IReadOnlyDictionary<uint, EnemyMovement> Movements { get; init; }

    /// <summary>Gets the slots of the enemies whose movement no source settles. One that is found out moves to <see cref="Movements"/>.</summary>
    public IReadOnlySet<uint> EnemiesNotKnown { get; init; } = FrozenSet<uint>.Empty;
}
