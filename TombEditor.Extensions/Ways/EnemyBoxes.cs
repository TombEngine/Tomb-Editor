using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;

namespace TombEditor.Extensions;

/// <summary>
/// The pathfinding boxes of a level at one moment. The numbers of the boxes are only those of this reading.
/// </summary>
/// <param name="revision">The revision of the level that they belong to.</param>
/// <param name="items">The boxes; the number of a box is its place in the list.</param>
[Experimental(ExperimentalTypes.Ways)]
public sealed class EnemyBoxes(long revision, IReadOnlyList<EnemyBox> items)
{
    private readonly Lazy<ILookup<RoomId, (SectorArea Sectors, EnemyBox Box)>> _byRoom
        = new(() => items.SelectMany(static box => box.Parts, static (box, part) => (part, box)).ToLookup(static entry => entry.part.Room, static entry => (entry.part.Sectors, entry.box)));

    /// <summary>Gets the revision of the level that they belong to (<see cref="IOpenLevel.Revision"/>).</summary>
    public long Revision => revision;

    /// <summary>Gets the boxes; the number of a box is its place in the list.</summary>
    public IReadOnlyList<EnemyBox> Items => items;

    /// <summary>Gets the kinds of movement for which the engine of the level has zones, in the order of the level file.</summary>
    public IReadOnlyList<EnemyZone> Zones { get; init; } = [];

    /// <summary>Gets what is wrong with the boxes, or an empty list. A build of the level warns of most of it too.</summary>
    public IReadOnlyList<EnemyBoxWarning> Warnings { get; init; } = [];

    /// <summary>Gets whether the level has more boxes than its engine takes. No enemy finds a way in the game then.</summary>
    public bool IsBoxLimitReached { get; init; }

    /// <summary>Gets whether the level has more links between boxes than its engine takes, so that some are missing in the game and here.</summary>
    public bool IsLinkLimitReached { get; init; }

    /// <summary>Finds the box of a sector.</summary>
    /// <param name="place">The sector.</param>
    /// <returns>The box, or <see langword="null"/> where no enemy can be, such as in a wall.</returns>
    public EnemyBox? Find(LevelPlace place)
        => _byRoom.Value[place.Room].FirstOrDefault(entry => Contains(entry.Sectors, place)).Box;

    private static bool Contains(SectorArea area, LevelPlace place)
        => place.X >= area.X && place.Z >= area.Z && place.X < area.X + area.Width && place.Z < area.Z + area.Length;
}

/// <summary>
/// A rectangle of sectors with one floor height, over which the engine finds the ways of enemies.
/// </summary>
/// <param name="Number">The number of the box, which other boxes name it by.</param>
/// <param name="Room">The room that it was made for. It can reach into the rooms beside it.</param>
/// <param name="Floor">The height of its floor in units of the level.</param>
[Experimental(ExperimentalTypes.Ways)]
public sealed record EnemyBox(int Number, RoomId Room, int Floor)
{
    /// <summary>Gets its sectors, room by room. A box whose sectors all belong to other boxes too can have none. The 3D view colors fewer sectors, because these also hold those in doorways and over openings in the floor, and
    /// for a box that is there with the flip maps on and off, those of the base room and of the flip room.</summary>
    public IReadOnlyList<EnemyBoxPart> Parts { get; init; } = [];

    /// <summary>Gets the boxes that an enemy can get to from it, when its own movement allows the step.</summary>
    public IReadOnlyList<EnemyBoxLink> Links { get; init; } = [];

    /// <summary>Gets its zone for each kind of movement that the engine has (<see cref="EnemyBoxes.Zones"/>), in the same order.</summary>
    /// <example>
    /// Colors the sectors of a room by the zones of the climbing enemies:
    /// <code>
    /// marks.ShowSectors([.. boxes.Items
    ///     .Where(box => box.GetZone(EnemyZone.Human) is not null)
    ///     .SelectMany(box => box.Parts, (box, part) => new SectorMark(part.Room, part.Sectors, PickColor(box.GetZone(EnemyZone.Human)!.Value)))]);
    /// </code>
    /// </example>
    public IReadOnlyList<EnemyBoxZone> Zones { get; init; } = [];

    /// <summary>Gets whether the floor is too steep to walk on.</summary>
    public bool IsSlope { get; init; }

    /// <summary>Gets whether it has the Box flag, so that a door or a pushable block, for example, can close it.</summary>
    public bool IsBlockable { get; init; }

    /// <summary>Gets whether it is closed when the level begins, until something opens it.</summary>
    public bool IsBlockedAtStart { get; init; }

    /// <summary>Gets whether an enemy in it is in water while the flip maps are off.</summary>
    public bool IsWater { get; init; }

    /// <summary>Gets whether an enemy in it is in water while the flip maps are on.</summary>
    public bool IsWaterWhenFlipped { get; init; }

    /// <summary>Gets whether its water is shallow enough to wade, which only TombEngine tells apart. Water can be shallow and still deep enough to swim, so <see cref="IsWater"/> can be set as well.</summary>
    public bool IsShallowWater { get; init; }

    /// <summary>Gets whether there are monkey bars over its sectors, in the engines that have them.</summary>
    public bool HasMonkeySwing { get; init; }

    /// <summary>Gets whether it is there while the flip maps are off.</summary>
    public bool IsThere { get; init; }

    /// <summary>Gets whether it is there while the flip maps are on.</summary>
    public bool IsThereWhenFlipped { get; init; }

    /// <summary>Gets its zone for one kind of movement.</summary>
    /// <param name="kind">The kind of movement, such as <see cref="EnemyMovement.Zone"/>.</param>
    /// <param name="isFlipped">Whether the flip maps are on.</param>
    /// <returns>The number of the zone, or <see langword="null"/> when the engine has no such zones or the box is not there.</returns>
    public int? GetZone(EnemyZone kind, bool isFlipped = false)
    {
        if (!(isFlipped ? IsThereWhenFlipped : IsThere))
            return null;

        foreach (EnemyBoxZone zone in Zones)
        {
            if (zone.Kind == kind)
                return isFlipped ? zone.NumberWhenFlipped : zone.Number;
        }

        return null;
    }
}

/// <summary>
/// The zone of a box for one kind of movement.
/// </summary>
/// <remarks>
/// An enemy never gets from a box to one with another zone, unless it is one that does not ask for the zones (<see cref="EnemyMovement.IgnoresZones"/>) or that moves in another way in water
/// (<see cref="EnemyMovement.InWater"/>). In the same zone there can still be no way, because the steps and drops of the enemy count too: <see cref="IEnemyWays.FindWayAsync"/> tells. The number means something only beside
/// the others of the same kind and the same state of the flip maps.
/// </remarks>
/// <param name="Kind">The kind of movement.</param>
/// <param name="Number">The zone while the flip maps are off, from 1. It means nothing for a box that is not there then.</param>
/// <param name="NumberWhenFlipped">The zone while the flip maps are on, from 1. It means nothing for a box that is not there then.</param>
[Experimental(ExperimentalTypes.Ways)]
public readonly record struct EnemyBoxZone(EnemyZone Kind, int Number, int NumberWhenFlipped);

/// <summary>
/// The sectors of a box in one room.
/// </summary>
/// <param name="Room">The room.</param>
/// <param name="Sectors">The sectors.</param>
[Experimental(ExperimentalTypes.Ways)]
public sealed record EnemyBoxPart(RoomId Room, SectorArea Sectors);

/// <summary>
/// What joins a box to the next one.
/// </summary>
/// <param name="Box">The number of the next box.</param>
[Experimental(ExperimentalTypes.Ways)]
public sealed record EnemyBoxLink(int Box)
{
    /// <summary>Gets whether only a jump over a gap gets there.</summary>
    public bool IsJump { get; init; }

    /// <summary>Gets whether a monkey swing leads there.</summary>
    public bool IsMonkeySwing { get; init; }
}
