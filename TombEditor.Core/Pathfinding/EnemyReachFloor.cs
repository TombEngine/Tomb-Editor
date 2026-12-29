using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using TombLib;
using TombLib.LevelData;

namespace TombEditor.Pathfinding;

/// <summary>The floor that an enemy can get to: which sectors, and the shapes that show them. It does not change with the level; a new one is made instead.</summary>
/// <param name="Rooms">The rooms with such a floor.</param>
/// <param name="Vertices">The triangles of all rooms in world units, three corners each. Each room names its parts of them.</param>
public sealed record EnemyReachFloor(IReadOnlyList<EnemyReachRoom> Rooms, ReadOnlyMemory<Vector3> Vertices)
{
    /// <summary>Gets a floor without a sector.</summary>
    public static EnemyReachFloor Empty { get; } = new([], ReadOnlyMemory<Vector3>.Empty);

    /// <summary>Gets the number of sectors.</summary>
    public int SectorCount { get; } = Rooms.Sum(static room => room.Tiles.Count);

    /// <summary>Gets a value indicating whether a part of it is in a room full of water.</summary>
    public bool HasWater { get; } = Rooms.Any(static room => room.Room.Properties.Type == RoomType.Water);

    /// <summary>Gets a value indicating whether a part of it is in a room without water.</summary>
    public bool HasDryLand { get; } = Rooms.Any(static room => room.Room.Properties.Type != RoomType.Water);
}

/// <summary>The sectors of one room that an enemy can get to.</summary>
/// <param name="Room">The room.</param>
/// <param name="Position">Where the room was when the shapes were made.</param>
/// <param name="Size">The size of the room then, in sectors.</param>
/// <param name="Tiles">The sectors, each with a floor of its own; one that is open to the room below is not among them.</param>
/// <param name="Ground">The triangles of the sectors without the Box flag.</param>
/// <param name="BoxGround">The triangles of the sectors with the Box flag.</param>
/// <param name="Outline">The triangles of the line round the area and round the sector of the enemy.</param>
/// <param name="BoxStripes">The triangles of the stripes on the sectors with the Box flag.</param>
public sealed record EnemyReachRoom(
    Room Room,
    VectorInt3 Position,
    VectorInt2 Size,
    IReadOnlyList<EnemyReachTile> Tiles,
    VertexRange Ground,
    VertexRange BoxGround,
    VertexRange Outline,
    VertexRange BoxStripes)
{
    /// <summary>Gets a value indicating whether the room is still where the shapes are, with the same size.</summary>
    public bool IsInPlace => Room.WorldPos == Position && Room.SectorSize == Size;
}

/// <summary>A sector that an enemy can get to.</summary>
/// <param name="Sector">The sector, in its room.</param>
/// <param name="HasBoxFlag">Whether it has the Box flag, so a door or another object can block it in the game.</param>
/// <param name="OnlyThroughBoxSectors">Whether it has the Box flag, or the enemy only gets to it over sectors with the Box flag.</param>
public readonly record struct EnemyReachTile(VectorInt2 Sector, bool HasBoxFlag, bool OnlyThroughBoxSectors);

/// <summary>A part of a list of vertices.</summary>
/// <param name="First">The first vertex.</param>
/// <param name="Count">The number of vertices.</param>
public readonly record struct VertexRange(int First, int Count);
