#nullable enable

using System.Collections.Generic;

namespace TombLib.LevelData.Analysis.Spatial;

/// <summary>Where a world point is.</summary>
public enum PointPlace
{
    /// <summary>In the open space of a room.</summary>
    Open,

    /// <summary>Inside a wall of the nearest room, or in the wall half of a diagonal wall.</summary>
    InWall,

    /// <summary>Under the floor of the nearest room.</summary>
    BelowFloor,

    /// <summary>Above the ceiling of the nearest room.</summary>
    AboveCeiling,

    /// <summary>Over no room at all.</summary>
    OutsideRooms
}

/// <summary>What is at a world point.</summary>
/// <param name="WorldSector">The world sector of the point, in sectors on X and Z.</param>
/// <param name="U">The fraction of the point in its sector on X, 0 to 1.</param>
/// <param name="V">The fraction of the point in its sector on Z, 0 to 1.</param>
/// <param name="Column">The open sectors of every room over the world sector, from the lowest floor up.</param>
/// <param name="Cell">The sector whose open space holds the point, or the nearest one when none does, or <see langword="null"/> when no room is there.</param>
/// <param name="Place">Whether the point is in open space, and if not, how it misses it.</param>
/// <param name="Span">The open column of the point through floor and ceiling portals, when it is in open space.</param>
public sealed record PointProbe(
    VectorInt2 WorldSector,
    float U,
    float V,
    IReadOnlyList<RoomCell> Column,
    RoomCell? Cell,
    PointPlace Place,
    ColumnSpan? Span);
