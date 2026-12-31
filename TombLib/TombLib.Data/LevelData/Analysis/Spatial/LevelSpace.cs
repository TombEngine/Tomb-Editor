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
/// The space is the level with every flip map off, or with the given ones on: it holds one version of each room. Objects (doors, blocks) and
/// imported geometry are not part of it, and a bridge or a trapdoor only when a caller lays it as a deck (<see cref="Lay"/>); the floors and ceilings are the ones that Lara collides
/// with, ghost blocks included. A deck counts where it is said: the open column of a point and the way down of <see cref="Settle"/> are those of the rooms.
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
    private readonly Dictionary<VectorInt2, List<RoomCell>> _decks = [];

    // The movement rules ask for the same ones again and again.
    private readonly Dictionary<RoomCell, IReadOnlyList<RoomCell>> _stacks = [];

    /// <summary>Initializes a new instance of the <see cref="LevelSpace"/> class.</summary>
    /// <param name="level">The level, which the space reads as it is when a question is asked, except for what <see cref="Stack"/> has answered before.</param>
    /// <param name="flipMapsOn">The flip groups whose flip map is on, or <see langword="null"/> for none.</param>
    public LevelSpace(Level level, IReadOnlySet<int>? flipMapsOn = null)
    {
        Level = level;
        _flipMapsOn = flipMapsOn ?? new HashSet<int>();
        Rooms = [.. level.ExistingRooms.Where(room => VersionOf(room) == room)];
    }

    /// <summary>Gets the level.</summary>
    public Level Level { get; }

    /// <summary>Gets the flip groups whose flip map is on.</summary>
    public IReadOnlySet<int> FlipMapsOn
        => _flipMapsOn;

    /// <summary>Gets the rooms of the space: every room of the level that is not a flip room, and the flip room instead where the flip map is on.</summary>
    public IReadOnlyList<Room> Rooms { get; }

    /// <summary>Gets the places on the decks that were laid in the space.</summary>
    public IEnumerable<RoomCell> Decks
        => _decks.Values.SelectMany(static decks => decks);

    /// <summary>Lays a deck over a sector. It lies in the room that holds the space over its top.</summary>
    /// <param name="cell">A sector of the column that the deck is in.</param>
    /// <param name="deck">The deck.</param>
    /// <returns>The place on the deck, or <see langword="null"/> when its top is inside a wall, a floor or a ceiling, or in water, where Lara swims past it.</returns>
    public RoomCell? Lay(RoomCell cell, Deck deck)
    {
        const float center = 0.5f;

        if (Locate(cell with { Deck = null }, center, center, deck.TopAt(center, center) + 1.0f) is not { IsWater: false } holder)
            return null;

        RoomCell place = holder with { Deck = deck };

        if (!_decks.TryGetValue(place.WorldSector, out List<RoomCell>? decks))
            _decks[place.WorldSector] = decks = [];

        decks.Add(place);
        return place;
    }

    /// <summary>Gets the places on the decks over a place, in its open space up to the first ceiling or the first water.</summary>
    /// <param name="place">The place.</param>
    /// <returns>The places, whether Lara can stand there or not.</returns>
    public IReadOnlyList<RoomCell> DecksOver(RoomCell place)
    {
        if (_decks.Count == 0 || !_decks.TryGetValue(place.WorldSector, out List<RoomCell>? decks))
            return [];

        return DecksOver(place, decks);
    }

    // A method of its own, because the lambda makes an object as soon as its method is entered.
    private IReadOnlyList<RoomCell> DecksOver(RoomCell place, List<RoomCell> decks)
    {
        float floor = place.FloorAt(0.5f, 0.5f);
        IReadOnlyList<RoomCell> stack = Stack(place);

        return [.. decks.Where(deck => deck != place && deck.FloorAt(0.5f, 0.5f) > floor && stack.Any(cell => cell.Room == deck.Room))];
    }

    /// <summary>Gets the places that Lara can get to in the column of a sector: the one that she falls to, and those on the decks over it.</summary>
    /// <param name="cell">The sector.</param>
    /// <returns>The places, the one of the rooms first.</returns>
    public IReadOnlyList<RoomCell> SupportsOf(RoomCell cell)
    {
        RoomCell settled = Settle(cell);

        return _decks.Count == 0 ? [settled] : [settled, .. DecksOver(settled).Where(static place => place.Deck is { CanStand: true })];
    }

    /// <summary>Gets the height of the ceiling over a place at a point: the ceiling of the rooms, or the underside of a deck below it that Lara does not get through.</summary>
    /// <param name="place">The place.</param>
    /// <param name="stack">The sectors of the open space above the place (<see cref="Stack"/>).</param>
    /// <param name="u">The fraction on X, 0 to 1.</param>
    /// <param name="v">The fraction on Z, 0 to 1.</param>
    /// <returns>The world height, Y up.</returns>
    public float CeilingOver(RoomCell place, IReadOnlyList<RoomCell> stack, float u, float v)
    {
        float ceiling = stack[^1].CeilingAt(u, v);

        foreach (RoomCell over in DecksOver(place))
        {
            if (over.Deck is { CanPass: false } deck)
                ceiling = Math.Min(ceiling, deck.UndersideAt(u, v));
        }

        return ceiling;
    }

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
        RoomCell floor = cell;
        RoomCell ceiling = cell;

        for (int step = 0; step < MaxVerticalSteps && Below(floor, u, v) is { } below; step++)
            floor = below;

        for (int step = 0; step < MaxVerticalSteps && Above(ceiling, u, v) is { } above; step++)
            ceiling = above;

        return new ColumnSpan(floor, floor.FloorAt(u, v), ceiling, ceiling.CeilingAt(u, v));
    }

    /// <summary>Gets the open space at a point of a sector around a height: up and down to the solid floors and ceilings of the rooms, or to the decks that Lara does not get through.</summary>
    /// <param name="cell">The sector.</param>
    /// <param name="u">The fraction on X, 0 to 1.</param>
    /// <param name="v">The fraction on Z, 0 to 1.</param>
    /// <param name="y">The world height. Inside a deck, the top of the deck counts as the floor.</param>
    /// <returns>The heights of the floor and the ceiling, Y up.</returns>
    public (float Floor, float Ceiling) OpeningAt(RoomCell cell, float u, float v, float y)
    {
        ColumnSpan column = ColumnAt(cell, u, v);
        (float floor, float ceiling) = (column.Floor, column.Ceiling);

        if (_decks.Count == 0 || !_decks.TryGetValue(cell.WorldSector, out List<RoomCell>? decks))
            return (floor, ceiling);

        foreach (RoomCell place in decks)
        {
            if (place.Deck is not { CanPass: false } deck || deck.TopAt(u, v) <= column.Floor || deck.TopAt(u, v) >= column.Ceiling)
                continue;

            if (deck.UndersideAt(u, v) >= y)
                ceiling = Math.Min(ceiling, deck.UndersideAt(u, v));
            else
                floor = Math.Max(floor, deck.TopAt(u, v));
        }

        return (floor, ceiling);
    }

    /// <summary>
    /// Gets the sector where Lara ends up when she enters a sector: the sector itself in water or on a floor, or the floor or water that she falls to
    /// through floor portals that are open over the whole sector. A place on a deck is where she stays, but a deck under her is not looked at.
    /// </summary>
    /// <param name="cell">The sector.</param>
    /// <returns>The place.</returns>
    public RoomCell Settle(RoomCell cell)
    {
        RoomCell settled = cell;

        if (cell.Deck is not null)
            return settled;

        for (int step = 0; step < MaxVerticalSteps && !settled.IsWater && BelowWhole(settled) is { } below; step++)
            settled = below;

        return settled;
    }

    /// <summary>
    /// Gets the sectors of the open space above a place, through ceiling portals that are open over the whole sector, up to the first ceiling or the
    /// first water: for a place on a floor the air above it, for a place in water the water sector and the air above its surface.
    /// The space keeps the answer, so a change of the level after it asks for another space.
    /// </summary>
    /// <param name="place">The place.</param>
    /// <returns>The sectors, the place first.</returns>
    public IReadOnlyList<RoomCell> Stack(RoomCell place)
    {
        if (_stacks.TryGetValue(place, out IReadOnlyList<RoomCell>? known))
            return known;

        var stack = new List<RoomCell> { place };
        RoomCell top = place;

        for (int step = 0; step < MaxVerticalSteps && AboveWhole(top) is { IsWater: false } above; step++)
        {
            stack.Add(above);
            top = above;
        }

        _stacks[place] = stack;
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
