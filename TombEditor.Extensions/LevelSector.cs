using System;
using System.Collections.Generic;

namespace TombEditor.Extensions;

/// <summary>
/// The sectors of a room at the moment they were read. They do not follow later changes.
/// </summary>
public sealed record RoomSectors
{
    /// <summary>Gets the room.</summary>
    public required RoomId Room { get; init; }

    /// <summary>Gets the revision that was read, to compare with <see cref="IOpenLevel.Revision"/>.</summary>
    public long Revision { get; init; }

    /// <summary>Gets the number of sectors along X, with the outer walls.</summary>
    public required int Width { get; init; }

    /// <summary>Gets the number of sectors along Z, with the outer walls.</summary>
    public required int Length { get; init; }

    /// <summary>Gets all sectors: those of the smallest X first, each row in the order of Z.</summary>
    public required IReadOnlyList<LevelSector> Sectors { get; init; }

    /// <summary>Gets a sector.</summary>
    /// <param name="x">The sector along X, from 0, which is the outer wall in the west.</param>
    /// <param name="z">The sector along Z, from 0, which is the outer wall in the south.</param>
    /// <returns>The sector.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The room has no such sector.</exception>
    public LevelSector this[int x, int z]
    {
        get
        {
            ArgumentOutOfRangeException.ThrowIfNegative(x);
            ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(x, Width);
            ArgumentOutOfRangeException.ThrowIfNegative(z);
            ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(z, Length);

            return Sectors[x * Length + z];
        }
    }
}

/// <summary>
/// A sector of a room, which is 1024 units wide. North is towards the greater Z and east towards the greater X.
/// </summary>
public sealed record LevelSector
{
    /// <summary>Gets the place along X, from 0, which is the outer wall in the west.</summary>
    public required int X { get; init; }

    /// <summary>Gets the place along Z, from 0, which is the outer wall in the south.</summary>
    public required int Z { get; init; }

    /// <summary>Gets what the sector is.</summary>
    public required LevelSectorKind Kind { get; init; }

    /// <summary>Gets the floor. A wall has one too, which shows when it becomes a floor.</summary>
    public required LevelSurface Floor { get; init; }

    /// <summary>Gets the ceiling. A wall has one too, which shows when it becomes a floor.</summary>
    public required LevelSurface Ceiling { get; init; }

    /// <summary>Gets the flags.</summary>
    public LevelSectorFlags Flags { get; init; }

    /// <summary>Gets the portal in the floor, or <see langword="null"/>.</summary>
    public ObjectId? FloorPortal { get; init; }

    /// <summary>Gets the portal in the ceiling, or <see langword="null"/>.</summary>
    public ObjectId? CeilingPortal { get; init; }

    /// <summary>Gets the portal in the outer wall, or <see langword="null"/>.</summary>
    public ObjectId? WallPortal { get; init; }

    /// <summary>Gets the triggers of the sector in their order. The first one sets the sector up, unless one of a type that the game waits for, such as a switch or a key, is behind it.</summary>
    public IReadOnlyList<ObjectId> Triggers { get; init; } = [];

    /// <summary>
    /// Gets the faces that the sector shows, each with its texture. A face without a texture is among them; one that the heights leave no room for, or that a portal takes the place of, is not.
    /// </summary>
    public IReadOnlyList<FaceTexture> Faces { get; init; } = [];
}

/// <summary>
/// What a sector can be. A later version can add some.
/// </summary>
public enum LevelSectorKind
{
    /// <summary>It has a floor and a ceiling, which can have a diagonal step.</summary>
    Floor,

    /// <summary>It is a wall as a whole.</summary>
    Wall,

    /// <summary>One half is a wall, the other one has a floor and a ceiling (<see cref="LevelSurface.Diagonal"/>).</summary>
    DiagonalWall,

    /// <summary>It is part of the outer wall of the room and always stays that.</summary>
    Border
}

/// <summary>
/// The flags of a sector. A later version can add some.
/// </summary>
[Flags]
public enum LevelSectorFlags
{
    /// <summary>It has none.</summary>
    None = 0,

    /// <summary>Enemies do not walk here.</summary>
    Box = 1,

    /// <summary>Lara dies here.</summary>
    Death = 1 << 1,

    /// <summary>Lara can swing along the ceiling.</summary>
    MonkeySwing = 1 << 2,

    /// <summary>Lara can climb the wall in the north of the sector.</summary>
    ClimbNorth = 1 << 3,

    /// <summary>Lara can climb the wall in the east of the sector.</summary>
    ClimbEast = 1 << 4,

    /// <summary>Lara can climb the wall in the south of the sector.</summary>
    ClimbSouth = 1 << 5,

    /// <summary>Lara can climb the wall in the west of the sector.</summary>
    ClimbWest = 1 << 6,

    /// <summary>The sector is marked as not walkable.</summary>
    NotWalkable = 1 << 7,

    /// <summary>The mechanical beetle stops here. In a level for TR3 it steers the minecart.</summary>
    Beetle = 1 << 8,

    /// <summary>The triggers wait for a trigger triggerer. In a level for TR3 it steers the minecart.</summary>
    TriggerTriggerer = 1 << 9,

    /// <summary>The floor is solid although it has a portal.</summary>
    SolidFloor = 1 << 10
}

/// <summary>
/// A corner of a sector.
/// </summary>
public enum SectorCorner
{
    /// <summary>No corner.</summary>
    None,

    /// <summary>The corner of the smaller X and the greater Z.</summary>
    NorthWest,

    /// <summary>The corner of the greater X and the greater Z.</summary>
    NorthEast,

    /// <summary>The corner of the greater X and the smaller Z.</summary>
    SouthEast,

    /// <summary>The corner of the smaller X and the smaller Z.</summary>
    SouthWest
}
