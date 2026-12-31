#nullable enable

namespace TombLib.LevelData.Compilers.Pathfinding;

/// <summary>
/// A box of the enemy pathfinding data: a rectangle of sectors with one floor height that enemies walk on. The bounds are world sector coordinates with
/// the maximum ones exclusive; the height is in the height unit of the engine (<see cref="PathfindingRules"/>) and grows upward.
/// </summary>
public sealed class PathfindingBox
{
    /// <summary>The value of <see cref="OverlapIndex"/> for a box that has no overlaps.</summary>
    public const int NoOverlaps = -1;

    internal PathfindingBox(Room room, int height)
    {
        Room = room;
        Height = height;
    }

    /// <summary>Gets the lowest sector of the box on X.</summary>
    public int Xmin { get; internal set; }

    /// <summary>Gets the sector after the highest one of the box on X.</summary>
    public int Xmax { get; internal set; }

    /// <summary>Gets the lowest sector of the box on Z.</summary>
    public int Zmin { get; internal set; }

    /// <summary>Gets the sector after the highest one of the box on Z.</summary>
    public int Zmax { get; internal set; }

    /// <summary>Gets the height of the floor in the height unit of the engine, higher values up.</summary>
    public int Height { get; }

    /// <summary>Gets the index of the first overlap of the box, or <see cref="NoOverlaps"/>.</summary>
    public int OverlapIndex { get; internal set; } = NoOverlaps;

    /// <summary>Gets the room the box was found in: the room of its first sector after going through the floor portals below it.</summary>
    public Room Room { get; internal set; }

    /// <summary>Gets a value that says whether the floor is too steep for the enemies that walk (where the engine marks slopes in boxes).</summary>
    public bool Slope { get; internal set; }

    /// <summary>
    /// Gets a value that says whether the box is the one sector of a sector with the box flag, which doors and other objects can block (BLOCKABLE in the
    /// engines).
    /// </summary>
    public bool Blockable { get; internal set; }

    /// <summary>Gets a value that says whether the sectors of the box have a monkey swing.</summary>
    public bool Monkey { get; internal set; }

    /// <summary>Gets a value that says whether the box is under water.</summary>
    public bool Water { get; internal set; }

    /// <summary>Gets a value that says whether the box is in water shallow enough to wade (TombEngine only).</summary>
    public bool Shallow { get; internal set; }

    /// <summary>Gets a value that says whether the box exists while the flip maps are off.</summary>
    public bool Unflipped { get; internal set; }

    /// <summary>Gets a value that says whether the box exists while the flip maps are on.</summary>
    public bool Flipped { get; internal set; }
}
