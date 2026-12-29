using System;
using System.Collections.Generic;
using System.Numerics;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.Compilers.Pathfinding;
using TombLib.LevelData.Compilers.Pathfinding.Preview;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorEnums.Extensions;
using TombLib.LevelData.SectorStructs;

namespace TombEditor.Pathfinding;

/// <summary>Makes the floor that an enemy can get to (<see cref="EnemyReachFloor"/>) from the boxes that it gets to and the sectors of the rooms.</summary>
internal sealed class EnemyReachFloorBuilder
{
    /// <summary>The width of the line round the area, in world units.</summary>
    internal const float OutlineWidth = 64.0f;

    // The stripes run along X = Z through the whole level: the distance from one to the next and the half of their width, both measured along X.
    private const float StripeDistance = Level.SectorSizeUnit / 2.0f;
    private const float StripeHalfWidth = 40.0f;

    private readonly PathfindingPreview _preview;
    private readonly EnemyReachArea _area;
    private readonly bool _flipped;

    private readonly List<EnemyReachRoom> _rooms = [];
    private readonly List<Vector3> _vertices = [];
    private readonly List<Vector3> _boxGround = [];
    private readonly List<Vector3> _outline = [];
    private readonly List<Vector3> _boxStripes = [];

    private EnemyReachFloorBuilder(PathfindingPreview preview, EnemyReachArea area, bool flipped)
    {
        _preview = preview;
        _area = area;
        _flipped = flipped;
    }

    /// <summary>Makes the floor. It reads the rooms of the level, so it runs on the thread that changes them.</summary>
    /// <param name="preview">The boxes of the level as it is now.</param>
    /// <param name="area">The boxes that the enemy gets to.</param>
    /// <param name="flipped">Whether the flip maps are on.</param>
    /// <returns>The floor.</returns>
    public static EnemyReachFloor Build(PathfindingPreview preview, EnemyReachArea area, bool flipped)
    {
        var builder = new EnemyReachFloorBuilder(preview, area, flipped);

        foreach (Room room in preview.Data.Rooms)
        {
            if (PathfindingPreview.RoomIn(room, flipped) == room)
                builder.AddRoom(room);
        }

        return new EnemyReachFloor(builder._rooms, builder._vertices.ToArray());
    }

    private void AddRoom(Room room)
    {
        var tiles = new List<EnemyReachTile>();
        int first = _vertices.Count;

        // The border of a room has no box: what lies behind a portal in it belongs to the next room.
        for (int x = 1; x < room.NumXSectors - 1; x++)
        {
            for (int z = 1; z < room.NumZSectors - 1; z++)
            {
                int box = _preview.BoxAt(room, x, z);

                if (box == PathfindingData.NoBox || _area.Boxes[box] == EnemyBoxAccess.None)
                    continue;

                var sector = new VectorInt2(x, z);
                bool hasBoxFlag = _preview.Data.Boxes[box].Blockable;

                if (AddSector(room, sector, hasBoxFlag))
                    tiles.Add(new EnemyReachTile(sector, hasBoxFlag, _area.Boxes[box] == EnemyBoxAccess.ThroughBlockable));
            }
        }

        if (tiles.Count == 0)
            return;

        var ground = new VertexRange(first, _vertices.Count - first);
        _rooms.Add(new EnemyReachRoom(room, room.WorldPos, room.SectorSize, tiles, ground, Append(_boxGround), Append(_outline), Append(_boxStripes)));
    }

    private VertexRange Append(List<Vector3> part)
    {
        var range = new VertexRange(_vertices.Count, part.Count);

        _vertices.AddRange(part);
        part.Clear();
        return range;
    }

    // Adds the floor of a sector. A sector that is open to the room below has none: the enemy stands on the floor down there, which is shown in that room.
    private bool AddSector(Room room, VectorInt2 sector, bool hasBoxFlag)
    {
        SectorSurface surface = room.GetSector(sector).GetCollisionSurface(floor: true);
        RoomConnectionType opening = OpeningOf(room, sector);

        if (opening == RoomConnectionType.FullPortal)
            return false;

        Vector3 offset = room.WorldPos + new Vector3(sector.X, 0.0f, sector.Y) * Level.SectorSizeUnit;
        bool alongXEqualsZ = IsCutAlongXEqualsZ(surface, opening);

        // The sector of the enemy has a line on all sides, so it is found when something else is selected.
        bool isStart = _area.From.Room == room && _area.From.X == sector.X && _area.From.Z == sector.Y;
        OutlinedSides sides = isStart ? OutlinedSides.All : SidesWithoutReach(room, sector);

        ReadOnlySpan<SectorEdge> corners = alongXEqualsZ ? [SectorEdge.XnZp, SectorEdge.XpZn] : [SectorEdge.XnZn, SectorEdge.XpZp];

        foreach (SectorEdge corner in corners)
        {
            if (!IsOpen(opening, corner))
                AddTriangle(TriangleAt(surface, corner, alongXEqualsZ), offset, hasBoxFlag, sides);
        }

        return true;
    }

    private void AddTriangle(FloorPolygon triangle, Vector3 offset, bool hasBoxFlag, OutlinedSides sides)
    {
        triangle.AddTo(hasBoxFlag ? _boxGround : _vertices, offset);

        FloorPolygon rest = triangle;

        if (sides.HasFlag(OutlinedSides.LowX))
            rest = TakeOutline(rest.Cut(-1.0f, 0.0f, -OutlineWidth), offset);

        if (sides.HasFlag(OutlinedSides.HighX))
            rest = TakeOutline(rest.Cut(1.0f, 0.0f, Level.SectorSizeUnit - OutlineWidth), offset);

        if (sides.HasFlag(OutlinedSides.LowZ))
            rest = TakeOutline(rest.Cut(0.0f, -1.0f, -OutlineWidth), offset);

        if (sides.HasFlag(OutlinedSides.HighZ))
            rest = TakeOutline(rest.Cut(0.0f, 1.0f, Level.SectorSizeUnit - OutlineWidth), offset);

        if (hasBoxFlag)
            AddStripes(rest, offset);
    }

    // The line lies on the outer part of a cut, and what is inside goes on, so the parts of the line at a corner do not cover each other.
    private FloorPolygon TakeOutline((FloorPolygon Inside, FloorPolygon Outside) cut, Vector3 offset)
    {
        cut.Outside.AddTo(_outline, offset);
        return cut.Inside;
    }

    private void AddStripes(FloorPolygon rest, Vector3 offset)
    {
        for (float middle = -Level.SectorSizeUnit; middle <= Level.SectorSizeUnit && !rest.IsEmpty; middle += StripeDistance)
        {
            FloorPolygon fromStripeOn = rest.Cut(1.0f, -1.0f, middle - StripeHalfWidth).Above;
            (FloorPolygon stripe, rest) = fromStripeOn.Cut(1.0f, -1.0f, middle + StripeHalfWidth);
            stripe.AddTo(_boxStripes, offset);
        }
    }

    private OutlinedSides SidesWithoutReach(Room room, VectorInt2 sector)
    {
        OutlinedSides sides = OutlinedSides.None;

        if (!IsReached(room, sector + new VectorInt2(-1, 0)))
            sides |= OutlinedSides.LowX;

        if (!IsReached(room, sector + new VectorInt2(1, 0)))
            sides |= OutlinedSides.HighX;

        if (!IsReached(room, sector + new VectorInt2(0, -1)))
            sides |= OutlinedSides.LowZ;

        if (!IsReached(room, sector + new VectorInt2(0, 1)))
            sides |= OutlinedSides.HighZ;

        return sides;
    }

    // A sector in the border of the room with an open portal is the one behind the portal.
    private bool IsReached(Room room, VectorInt2 sector)
    {
        if (room.GetSector(sector).WallPortal is { IsTraversable: true } portal)
        {
            Room behind = PathfindingPreview.RoomIn(portal.AdjoiningRoom, _flipped);

            sector += room.SectorPos - behind.SectorPos;
            room = behind;
        }

        int box = _preview.BoxAt(room, sector.X, sector.Y);
        return box != PathfindingData.NoBox && _area.Boxes[box] != EnemyBoxAccess.None;
    }

    private static RoomConnectionType OpeningOf(Room room, VectorInt2 sector)
        => room.GetSector(sector).FloorPortal is null ? RoomConnectionType.NoPortal : PortalConnections.OfFloor(room, sector, includeGhostBlock: true).TraversableType;

    // A flat floor that is open in one triangle is cut along the edge of the opening.
    private static bool IsCutAlongXEqualsZ(SectorSurface surface, RoomConnectionType opening)
    {
        return opening switch
        {
            RoomConnectionType.TriangularPortalXnZp or RoomConnectionType.TriangularPortalXpZn => true,
            RoomConnectionType.TriangularPortalXnZn or RoomConnectionType.TriangularPortalXpZp => false,
            _ => surface.SplitDirectionIsXEqualsZWithDiagonalSplit
        };
    }

    private static bool IsOpen(RoomConnectionType opening, SectorEdge corner)
    {
        return opening switch
        {
            RoomConnectionType.TriangularPortalXnZn => corner == SectorEdge.XnZn,
            RoomConnectionType.TriangularPortalXpZn => corner == SectorEdge.XpZn,
            RoomConnectionType.TriangularPortalXnZp => corner == SectorEdge.XnZp,
            RoomConnectionType.TriangularPortalXpZp => corner == SectorEdge.XpZp,
            _ => false
        };
    }

    // The triangle of a floor that has a corner alone, with the two corners on the diagonal.
    private static FloorPolygon TriangleAt(SectorSurface surface, SectorEdge corner, bool alongXEqualsZ)
    {
        bool isStep = surface.DiagonalSplit != DiagonalSplit.None && corner == surface.DiagonalSplit.GetApex();
        SurfaceHalf half = isStep ? SurfaceHalf.Step : SurfaceHalf.Main;
        (SectorEdge first, SectorEdge second) = alongXEqualsZ ? (SectorEdge.XnZn, SectorEdge.XpZp) : (SectorEdge.XnZp, SectorEdge.XpZn);

        return new FloorPolygon([PointAt(corner), PointAt(first), PointAt(second)]);

        Vector3 PointAt(SectorEdge edge)
        {
            float x = edge is SectorEdge.XpZn or SectorEdge.XpZp ? Level.SectorSizeUnit : 0.0f;
            float z = edge is SectorEdge.XnZp or SectorEdge.XpZp ? Level.SectorSizeUnit : 0.0f;
            return new Vector3(x, surface.GetHeight(edge, half), z);
        }
    }

    [Flags]
    private enum OutlinedSides
    {
        None = 0,
        LowX = 1,
        HighX = 2,
        LowZ = 4,
        HighZ = 8,
        All = LowX | HighX | LowZ | HighZ
    }
}
