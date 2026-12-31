#nullable enable

using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorEnums.Extensions;

namespace TombLib.LevelData.Analysis.Spatial;

/// <summary>One sector of one room: the room, and the sector in the coordinates of the room; and the deck in it, for a place on a bridge or a trapdoor over the sector.</summary>
/// <param name="Room">The room.</param>
/// <param name="X">The sector on X, in the room.</param>
/// <param name="Z">The sector on Z, in the room.</param>
/// <param name="Deck">The deck whose top is the floor of the place, or <see langword="null"/> for the sector itself (<see cref="LevelSpace.Decks"/>).</param>
public readonly record struct RoomCell(Room Room, int X, int Z, Deck? Deck = null)
{
    /// <summary>Gets the sector.</summary>
    public Sector Sector
        => Room.Sectors[X, Z];

    /// <summary>Gets the sector in world sectors: the position of the room plus the sector.</summary>
    public VectorInt2 WorldSector
        => new(Room.Position.X + X, Room.Position.Z + Z);

    /// <summary>Gets whether the room is under water.</summary>
    public bool IsWater
        => Room.Properties.Type == RoomType.Water;

    /// <summary>Gets the floor of the sector that Lara collides with, ghost block included, whatever deck is over it.</summary>
    public SurfaceShape Floor
        => SurfaceShape.CollisionFloor(Sector);

    /// <summary>Gets the ceiling that Lara collides with, ghost block included.</summary>
    public SurfaceShape Ceiling
        => SurfaceShape.CollisionCeiling(Sector);

    /// <summary>Gets the height of the floor of the place at a point of the sector, in world units.</summary>
    /// <param name="u">The fraction on X, 0 to 1.</param>
    /// <param name="v">The fraction on Z, 0 to 1.</param>
    /// <returns>The world height, Y up.</returns>
    public float FloorAt(float u, float v)
        => Deck?.TopAt(u, v) ?? Room.Position.Y + Floor.HeightAt(u, v);

    /// <summary>Gets the height of the ceiling at a point of the sector, in world units.</summary>
    /// <param name="u">The fraction on X, 0 to 1.</param>
    /// <param name="v">The fraction on Z, 0 to 1.</param>
    /// <returns>The world height, Y up.</returns>
    public float CeilingAt(float u, float v)
        => Room.Position.Y + Ceiling.HeightAt(u, v);

    /// <summary>
    /// Gets whether a point of the sector is inside a wall: a whole wall, or the wall triangle of a diagonal wall or of a ghost block.
    /// </summary>
    /// <param name="u">The fraction on X, 0 to 1.</param>
    /// <param name="v">The fraction on Z, 0 to 1.</param>
    /// <returns><see langword="true"/> when the point is in a wall.</returns>
    public bool IsSolidAt(float u, float v)
    {
        Sector sector = Sector;

        if (!sector.HasCollisionWall)
            return false;

        return sector.IsFullWall || SurfaceShape.IsOnSideOf(Floor.DiagonalSplit.GetMainCorner(), u, v);
    }
}
