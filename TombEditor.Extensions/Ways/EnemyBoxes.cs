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

    /// <summary>Gets whether it is there while the flip maps are off.</summary>
    public bool IsThere { get; init; }

    /// <summary>Gets whether it is there while the flip maps are on.</summary>
    public bool IsThereWhenFlipped { get; init; }
}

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
