#nullable enable

using System.Collections.Generic;

namespace TombLib.LevelData.Compilers.Pathfinding;

/// <summary>The enemy pathfinding data of a level: its boxes, their overlaps, the zones of every kind of enemy and the box of every sector.</summary>
public sealed class PathfindingData
{
    private readonly int[][][] _zones;
    private readonly IReadOnlyDictionary<Room, int[,]> _sectorBoxes;

    internal PathfindingData(IReadOnlyList<PathfindingBox> boxes, IReadOnlyList<PathfindingOverlap> overlaps, int[][][] zones,
        IReadOnlyDictionary<Room, int[,]> sectorBoxes)
    {
        Boxes = boxes;
        Overlaps = overlaps;
        _zones = zones;
        _sectorBoxes = sectorBoxes;
    }

    /// <summary>The value of <see cref="SectorBox"/> for a sector that is in no box.</summary>
    public const int NoBox = -1;

    /// <summary>Gets the boxes.</summary>
    public IReadOnlyList<PathfindingBox> Boxes { get; }

    /// <summary>Gets the overlaps, in the order of the boxes they belong to.</summary>
    public IReadOnlyList<PathfindingOverlap> Overlaps { get; }

    /// <summary>Gets the rooms that the generator went through.</summary>
    public IEnumerable<Room> Rooms => _sectorBoxes.Keys;

    /// <summary>
    /// Gets the zone of a box for a kind of enemy: an enemy that keeps to its zone never gets to a box with another one. Zones start at 1.
    /// </summary>
    /// <param name="zone">
    /// The kind of enemy: a <see cref="ClassicZone"/> value for the classic engines or a <see cref="TombEngineZone"/> value for TombEngine.
    /// </param>
    /// <param name="flipped">Whether the flip maps are on.</param>
    /// <param name="box">The index of the box.</param>
    public int Zone(int zone, bool flipped, int box)
        => _zones[flipped ? 1 : 0][zone][box];

    /// <summary>Gets the box of a sector of a room that the generator went through, or <see cref="NoBox"/>.</summary>
    /// <param name="room">The room.</param>
    /// <param name="x">The sector on X, in the room.</param>
    /// <param name="z">The sector on Z, in the room.</param>
    public int SectorBox(Room room, int x, int z)
        => _sectorBoxes[room][x, z];

    /// <summary>Gets the size of a room in sectors on X and Z when the generator went through it.</summary>
    internal (int X, int Z) SizeOf(Room room)
        => (_sectorBoxes[room].GetLength(0), _sectorBoxes[room].GetLength(1));
}
