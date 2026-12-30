#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using TombLib.LevelData.SectorEnums;

namespace TombLib.LevelData.Analysis.Spatial;

/// <summary>
/// The open space of a level, read from its rooms: which room holds a point, how the sectors of the rooms join across wall portals, and how the open
/// space of a sector runs on through floor and ceiling portals into the rooms below and above.
/// </summary>
/// <remarks>
/// <para>
/// The space is the level with every flip map off, or with the given ones on: it holds one version of each room. Objects (doors, blocks, bridges) and
/// imported geometry are not part of it; the floors and ceilings are the ones that Lara collides with, ghost blocks included.
/// </para>
/// <para>
/// Two kinds of question are asked. At a point of a sector (fractions <c>u</c> and <c>v</c>) a portal is open where it is open, including half of a
/// triangular portal. For a whole sector (the movement rules) only a portal that is open over the whole sector counts as open, so a sector that is half
/// portal and half floor is a floor Lara stands on. Heights are world units, Y up.
/// </para>
/// </remarks>
public sealed class LevelSpace
{
    // A portal chain of a column is never this long; the bound only keeps a broken level from looping.
    private const int MaxVerticalSteps = 64;

    // As many doorways can be on the short way to a sector close by, and the bound keeps a broken level from looping.
    private const int MaxDoorways = 8;

    private readonly IReadOnlySet<int> _flipMapsOn;

    /// <summary>Initializes a new instance of the <see cref="LevelSpace"/> class.</summary>
    /// <param name="level">The level, which the space reads as it is when a question is asked.</param>
    /// <param name="flipMapsOn">The flip groups whose flip map is on, or <see langword="null"/> for none.</param>
    public LevelSpace(Level level, IReadOnlySet<int>? flipMapsOn = null)
    {
        Level = level;
        _flipMapsOn = flipMapsOn ?? new HashSet<int>();
        Rooms = [.. level.ExistingRooms.Where(room => VersionOf(room) == room)];
    }

    /// <summary>Gets the level.</summary>
    public Level Level { get; }

    /// <summary>Gets the rooms of the space: every room of the level that is not a flip room, and the flip room instead where the flip map is on.</summary>
    public IReadOnlyList<Room> Rooms { get; }

    /// <summary>Gets the offset of one sector toward an axis direction.</summary>
    /// <param name="direction">The direction, one of the four axis directions.</param>
    /// <returns>The offset on X and Z.</returns>
    public static VectorInt2 OffsetOf(Direction direction) => direction switch
    {
        Direction.PositiveX => new VectorInt2(1, 0),
        Direction.NegativeX => new VectorInt2(-1, 0),
        Direction.PositiveZ => new VectorInt2(0, 1),
        Direction.NegativeZ => new VectorInt2(0, -1),
        _ => throw new ArgumentOutOfRangeException(nameof(direction), direction, "A step goes toward one of the four axis directions.")
    };

    /// <summary>Gets the opposite of an axis direction.</summary>
    /// <param name="direction">The direction.</param>
    /// <returns>The opposite direction.</returns>
    public static Direction Opposite(Direction direction) => direction switch
    {
        Direction.PositiveX => Direction.NegativeX,
        Direction.NegativeX => Direction.PositiveX,
        Direction.PositiveZ => Direction.NegativeZ,
        Direction.NegativeZ => Direction.PositiveZ,
        _ => throw new ArgumentOutOfRangeException(nameof(direction), direction, "A step goes toward one of the four axis directions.")
    };

    /// <summary>Gets the middle of the side of a sector that faces a direction, as fractions of the sector.</summary>
    /// <param name="direction">The direction, one of the four axis directions.</param>
    /// <returns>The fractions on X and Z.</returns>
    public static Vector2 EdgeMiddle(Direction direction) => direction switch
    {
        Direction.PositiveX => new Vector2(1.0f, 0.5f),
        Direction.NegativeX => new Vector2(0.0f, 0.5f),
        Direction.PositiveZ => new Vector2(0.5f, 1.0f),
        Direction.NegativeZ => new Vector2(0.5f, 0.0f),
        _ => throw new ArgumentOutOfRangeException(nameof(direction), direction, "A sector has four sides.")
    };

    /// <summary>Gets the four axis directions in a fixed order.</summary>
    public static IReadOnlyList<Direction> AxisDirections { get; } = [Direction.PositiveZ, Direction.PositiveX, Direction.NegativeZ, Direction.NegativeX];

    /// <summary>
    /// Gets the open sector of a room at a position of the room: the sector itself, or, for a wall portal, the sector of the room behind it.
    /// </summary>
    /// <param name="room">The room.</param>
    /// <param name="x">The sector on X, in the room.</param>
    /// <param name="z">The sector on Z, in the room.</param>
    /// <returns>The sector, or <see langword="null"/> for a wall or a position outside the room.</returns>
    public RoomCell? CellOf(Room room, int x, int z)
    {
        if (room.CoordinateInvalid(x, z))
            return null;

        Sector sector = room.Sectors[x, z];

        if (sector.WallPortal is { AdjoiningRoom: { } adjoining })
        {
            Room behind = VersionOf(adjoining);
            VectorInt2 local = new VectorInt2(room.Position.X + x, room.Position.Z + z) - behind.SectorPos;

            if (behind.CoordinateInvalid(local) || behind.Sectors[local.X, local.Y] is { } other && (other.IsFullWall || other.WallPortal is not null))
                return null;

            return new RoomCell(behind, local.X, local.Y);
        }

        return sector.IsFullWall ? null : new RoomCell(room, x, z);
    }

    /// <summary>
    /// Gets the open sector at a position that is reached from a room, through one doorway after another. As the games do it, a way over a corner of a room goes on in the room behind the nearest
    /// doorway, and a doorway that nobody can pass is a wall.
    /// </summary>
    /// <param name="room">The room.</param>
    /// <param name="sector">The sector on X and Z, in the room. It may lie outside.</param>
    /// <returns>The sector, or <see langword="null"/> for a wall.</returns>
    public RoomCell? CellBeyond(Room room, VectorInt2 sector)
    {
        VectorInt2 worldSector = room.SectorPos + sector;
        Room current = room;

        for (int step = 0; step < MaxDoorways; step++)
        {
            VectorInt2 local = worldSector - current.SectorPos;
            int z = Math.Clamp(local.Y, 0, current.NumZSectors - 1);
            int corner = z == 0 || z == current.NumZSectors - 1 ? 1 : 0;
            int x = Math.Clamp(local.X, corner, current.NumXSectors - 1 - corner);
            Sector found = current.Sectors[x, z];

            if (found.WallPortal is { AdjoiningRoom: { } adjoining } portal)
            {
                if (!portal.IsTraversable)
                    return null;

                current = VersionOf(adjoining);
                continue;
            }

            return found.IsFullWall || new VectorInt2(x, z) != local ? null : new RoomCell(current, x, z);
        }

        return null;
    }

    /// <summary>Gets the open sectors of every room over a world sector, wall portals left out.</summary>
    /// <param name="worldSector">The world sector, in sectors on X and Z.</param>
    /// <returns>The sectors, in the order of the rooms.</returns>
    public IEnumerable<RoomCell> CellsAt(VectorInt2 worldSector)
    {
        foreach (Room room in Rooms)
        {
            VectorInt2 local = worldSector - room.SectorPos;

            if (room.CoordinateInvalid(local))
                continue;

            Sector sector = room.Sectors[local.X, local.Y];

            if (sector.WallPortal is null && !sector.IsFullWall)
                yield return new RoomCell(room, local.X, local.Y);
        }
    }

    /// <summary>Steps from a sector to the sector next to it, through a wall portal when there is one.</summary>
    /// <param name="cell">The sector.</param>
    /// <param name="direction">The direction, one of the four axis directions.</param>
    /// <returns>The next sector, or <see langword="null"/> when a wall is in the way.</returns>
    public RoomCell? Step(RoomCell cell, Direction direction)
    {
        VectorInt2 offset = OffsetOf(direction);

        return CellOf(cell.Room, cell.X + offset.X, cell.Z + offset.Y);
    }

    /// <summary>Gets the sector below a point of a sector, when the floor there is an open portal.</summary>
    /// <param name="cell">The sector.</param>
    /// <param name="u">The fraction on X, 0 to 1.</param>
    /// <param name="v">The fraction on Z, 0 to 1.</param>
    /// <returns>The sector below, or <see langword="null"/> when the floor is solid there.</returns>
    public RoomCell? Below(RoomCell cell, float u, float v)
        => IsOpen(PortalConnections.OfFloor(cell.Room, new VectorInt2(cell.X, cell.Z), true), u, v) ? Across(cell, cell.Sector.FloorPortal) : null;

    /// <summary>Gets the sector above a point of a sector, when the ceiling there is an open portal.</summary>
    /// <param name="cell">The sector.</param>
    /// <param name="u">The fraction on X, 0 to 1.</param>
    /// <param name="v">The fraction on Z, 0 to 1.</param>
    /// <returns>The sector above, or <see langword="null"/> when the ceiling is solid there.</returns>
    public RoomCell? Above(RoomCell cell, float u, float v)
        => IsOpen(PortalConnections.OfCeiling(cell.Room, new VectorInt2(cell.X, cell.Z), true), u, v) ? Across(cell, cell.Sector.CeilingPortal) : null;

    /// <summary>Gets the sector below a sector whose whole floor is an open portal.</summary>
    /// <param name="cell">The sector.</param>
    /// <returns>The sector below, or <see langword="null"/> when any of the floor is solid.</returns>
    public RoomCell? BelowWhole(RoomCell cell)
        => IsWhollyOpen(PortalConnections.OfFloor(cell.Room, new VectorInt2(cell.X, cell.Z), true)) ? Across(cell, cell.Sector.FloorPortal) : null;

    /// <summary>Gets the sector above a sector whose whole ceiling is an open portal.</summary>
    /// <param name="cell">The sector.</param>
    /// <returns>The sector above, or <see langword="null"/> when any of the ceiling is solid.</returns>
    public RoomCell? AboveWhole(RoomCell cell)
        => IsWhollyOpen(PortalConnections.OfCeiling(cell.Room, new VectorInt2(cell.X, cell.Z), true)) ? Across(cell, cell.Sector.CeilingPortal) : null;

    /// <summary>
    /// Finds the sector of a column that holds a height at a point: from a sector, down through open floor portals or up through open ceiling portals.
    /// </summary>
    /// <param name="cell">A sector of the column.</param>
    /// <param name="u">The fraction on X, 0 to 1.</param>
    /// <param name="v">The fraction on Z, 0 to 1.</param>
    /// <param name="y">The world height.</param>
    /// <returns>The sector whose open space holds the height, or <see langword="null"/> when the height is inside a wall, a floor or a ceiling.</returns>
    public RoomCell? Locate(RoomCell cell, float u, float v, float y)
    {
        RoomCell current = cell;

        for (int step = 0; step < MaxVerticalSteps; step++)
        {
            if (current.IsSolidAt(u, v))
                return null;

            RoomCell? next;

            if (y < current.FloorAt(u, v))
                next = Below(current, u, v);
            else if (y > current.CeilingAt(u, v))
                next = Above(current, u, v);
            else
                return current;

            if (next is not { } found)
                return null;

            current = found;
        }

        return null;
    }

    /// <summary>Gets the open column at a point of a sector: the solid floor below it and the solid ceiling above it, through open portals.</summary>
    /// <param name="cell">The sector.</param>
    /// <param name="u">The fraction on X, 0 to 1.</param>
    /// <param name="v">The fraction on Z, 0 to 1.</param>
    /// <returns>The column.</returns>
    public ColumnSpan ColumnAt(RoomCell cell, float u, float v)
    {
        RoomCell floor = Follow(cell, current => Below(current, u, v));
        RoomCell ceiling = Follow(cell, current => Above(current, u, v));

        return new ColumnSpan(floor, floor.FloorAt(u, v), ceiling, ceiling.CeilingAt(u, v));
    }

    /// <summary>
    /// Gets the sector where Lara ends up when she enters a sector: the sector itself in water or on a floor, or the floor or water that she falls to
    /// through floor portals that are open over the whole sector.
    /// </summary>
    /// <param name="cell">The sector.</param>
    /// <returns>The place.</returns>
    public RoomCell Settle(RoomCell cell)
        => Follow(cell, current => current.IsWater ? null : BelowWhole(current));

    /// <summary>
    /// Gets the sectors of the open space above a place, through ceiling portals that are open over the whole sector, up to the first ceiling or the
    /// first water: for a place on a floor the air above it, for a place in water the water sector and the air above its surface.
    /// </summary>
    /// <param name="place">The place.</param>
    /// <returns>The sectors, the place first.</returns>
    public IReadOnlyList<RoomCell> Stack(RoomCell place)
    {
        var stack = new List<RoomCell> { place };
        RoomCell top = place;

        for (int step = 0; step < MaxVerticalSteps && AboveWhole(top) is { IsWater: false } above; step++)
        {
            stack.Add(above);
            top = above;
        }

        return stack;
    }

    /// <summary>Finds what is at a world point: the room and sector that hold it, or why none does, and the rooms over it.</summary>
    /// <param name="point">The world point, in world units, Y up.</param>
    /// <returns>The probe.</returns>
    public PointProbe Probe(Vector3 point)
    {
        var worldSector = new VectorInt2((int)MathF.Floor(point.X / Level.SectorSizeUnit), (int)MathF.Floor(point.Z / Level.SectorSizeUnit));
        float u = point.X / Level.SectorSizeUnit - worldSector.X;
        float v = point.Z / Level.SectorSizeUnit - worldSector.Y;

        List<RoomCell> cells = [.. CellsAt(worldSector).OrderBy(cell => cell.FloorAt(u, v))];

        foreach (RoomCell cell in cells)
        {
            if (cell.IsSolidAt(u, v) || point.Y < cell.FloorAt(u, v) || point.Y > cell.CeilingAt(u, v))
                continue;

            return new PointProbe(worldSector, u, v, cells, cell, PointPlace.Open, ColumnAt(cell, u, v));
        }

        if (cells.Count == 0)
            return new PointProbe(worldSector, u, v, cells, null, PointPlace.OutsideRooms, null);

        // The point is in no open space: name the room whose open space is nearest to it, and how it misses it.
        RoomCell nearest = cells.MinBy(cell => DistanceToSpace(cell, u, v, point.Y));
        PointPlace place;

        if (nearest.IsSolidAt(u, v))
            place = PointPlace.InWall;
        else if (point.Y < nearest.FloorAt(u, v))
            place = PointPlace.BelowFloor;
        else
            place = PointPlace.AboveCeiling;

        return new PointProbe(worldSector, u, v, cells, nearest, place, null);
    }

    /// <summary>Gets the version of a room that the space holds: the flip room when its flip map is on, otherwise the base room.</summary>
    /// <param name="room">Either version of the room.</param>
    /// <returns>The version.</returns>
    public Room VersionOf(Room room)
    {
        Room baseRoom = BaseOf(room);

        return baseRoom.AlternateRoom is { } flipped && _flipMapsOn.Contains(baseRoom.AlternateGroup) ? flipped : baseRoom;
    }

    /// <summary>Gets the room that a flip room belongs to, or the room itself.</summary>
    /// <param name="room">The room.</param>
    /// <returns>The base room.</returns>
    public static Room BaseOf(Room room)
        => room.AlternateBaseRoom ?? room;

    private static float DistanceToSpace(RoomCell cell, float u, float v, float y)
    {
        if (cell.IsSolidAt(u, v))
            return 0.0f;

        return Math.Max(Math.Max(cell.FloorAt(u, v) - y, y - cell.CeilingAt(u, v)), 0.0f);
    }

    private static RoomCell Follow(RoomCell cell, Func<RoomCell, RoomCell?> next)
    {
        RoomCell current = cell;

        for (int step = 0; step < MaxVerticalSteps && next(current) is { } found; step++)
            current = found;

        return current;
    }

    private static bool IsOpen(RoomConnectionInfo connection, float u, float v) => connection.TraversableType switch
    {
        RoomConnectionType.NoPortal => false,
        RoomConnectionType.FullPortal => true,
        RoomConnectionType.TriangularPortalXnZp => SurfaceShape.IsOnSideOf(SectorEdge.XnZp, u, v),
        RoomConnectionType.TriangularPortalXpZp => SurfaceShape.IsOnSideOf(SectorEdge.XpZp, u, v),
        RoomConnectionType.TriangularPortalXpZn => SurfaceShape.IsOnSideOf(SectorEdge.XpZn, u, v),
        _ => SurfaceShape.IsOnSideOf(SectorEdge.XnZn, u, v)
    };

    private static bool IsWhollyOpen(RoomConnectionInfo connection)
        => connection.TraversableType == RoomConnectionType.FullPortal;

    private RoomCell? Across(RoomCell cell, PortalInstance? portal)
    {
        if (portal?.AdjoiningRoom is not { } adjoining)
            return null;

        Room other = VersionOf(adjoining);
        VectorInt2 local = cell.WorldSector - other.SectorPos;

        if (other.CoordinateInvalid(local) || other.Sectors[local.X, local.Y].IsFullWall)
            return null;

        return new RoomCell(other, local.X, local.Y);
    }
}
