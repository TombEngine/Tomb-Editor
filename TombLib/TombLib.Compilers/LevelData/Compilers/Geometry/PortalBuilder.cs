#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using TombLib.LevelData.Compilers.Collision;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorStructs;

namespace TombLib.LevelData.Compilers.Geometry;

/// <summary>
/// Builds the compiled portals of a room for both compilers: one quad for a wall portal, and one quad per plane of its sectors for a floor or ceiling
/// portal. The per-engine <see cref="PortalRules"/> give the unit the planes are built in.
/// </summary>
/// <remarks>
/// A point on the shared surface of a floor or ceiling portal belongs to the room below (the engines move a point at or below the floor of a portal sector
/// to the room below, and a point above the ceiling to the room above), and along X and Z a point belongs to the sector it is in. The classic engines draw
/// through a portal only when the camera is strictly in front of it. So a portal lies one unit beyond the first point of the room that owns it, where the
/// rooms meet at a whole unit: a ceiling portal one unit above the ceiling, and a wall portal on the negative side of a room one unit inside the wall
/// sector. A floor portal lies in the floor and a wall portal on the positive side in the face of the wall sector, which is already the first point of
/// the other room.
/// </remarks>
internal sealed class PortalBuilder
{
    private const int SectorSize = (int)Level.SectorSizeUnit;

    private readonly PortalRules _rules;

    /// <summary>Creates a builder with the rules of one compiler.</summary>
    /// <param name="rules">The rules of the compiler.</param>
    public PortalBuilder(PortalRules rules)
        => _rules = rules;

    /// <summary>
    /// Gets the portals of a room in the order the compilers write them: by sector, along X within each row of Z, and for each sector its wall, floor
    /// and ceiling portal, each portal once.
    /// </summary>
    /// <param name="room">The room.</param>
    public static List<PortalInstance> PortalsInSectorOrder(Room room)
    {
        var portals = new List<PortalInstance>();

        for (int z = 0; z < room.NumZSectors; z++)
        {
            for (int x = 0; x < room.NumXSectors; x++)
            {
                Sector sector = room.Sectors[x, z];

                if (sector.WallPortal is not null && !portals.Contains(sector.WallPortal))
                    portals.Add(sector.WallPortal);

                if (sector.FloorPortal is not null && !portals.Contains(sector.FloorPortal))
                    portals.Add(sector.FloorPortal);

                if (sector.CeilingPortal is not null && !portals.Contains(sector.CeilingPortal))
                    portals.Add(sector.CeilingPortal);
            }
        }

        return portals;
    }

    /// <summary>Gets the quads of a portal of a room: one for a wall portal, one per plane of its open sectors for a floor or ceiling portal.</summary>
    /// <param name="room">The room that owns the portal.</param>
    /// <param name="portal">The portal.</param>
    /// <exception cref="ArgumentOutOfRangeException">The portal has an unknown direction.</exception>
    public IEnumerable<PortalQuad> Quads(Room room, PortalInstance portal)
    {
        if (portal.Direction is PortalDirection.Floor or PortalDirection.Ceiling)
            return FloorCeilingPlanes(room, portal).Select(planeArea => FloorCeilingQuad(room, planeArea, portal.Direction == PortalDirection.Ceiling));

        return [WallQuad(room, portal)];
    }

    /// <summary>
    /// Gets the quad of a wall portal: a rectangle in the plane where the two rooms meet, from the lowest floor to the highest ceiling of the first sectors
    /// inside both rooms along the wall, so that neither room clips the other.
    /// </summary>
    /// <param name="room">The room that owns the portal.</param>
    /// <param name="portal">The portal, on one of the four walls.</param>
    /// <exception cref="ArgumentOutOfRangeException">The portal is not on a wall.</exception>
    public static PortalQuad WallQuad(Room room, PortalInstance portal)
    {
        (int lowest, int highest) = WallOpening(room, portal);
        int top = -highest;
        int bottom = -lowest;

        int xMin = portal.Area.X0 * SectorSize;
        int xMax = (portal.Area.X1 + 1) * SectorSize;
        int zMin = portal.Area.Y0 * SectorSize;
        int zMax = (portal.Area.Y1 + 1) * SectorSize;

        switch (portal.Direction)
        {
            case PortalDirection.WallPositiveZ:
                int positiveZ = zMax - SectorSize;
                return new PortalQuad([new(xMin, top, positiveZ), new(xMax, top, positiveZ), new(xMax, bottom, positiveZ), new(xMin, bottom, positiveZ)],
                    new VectorInt3(0, 0, -1));

            case PortalDirection.WallPositiveX:
                int positiveX = xMax - SectorSize;
                return new PortalQuad([new(positiveX, bottom, zMax), new(positiveX, top, zMax), new(positiveX, top, zMin), new(positiveX, bottom, zMin)],
                    new VectorInt3(-1, 0, 0));

            case PortalDirection.WallNegativeZ:
                int negativeZ = zMin + SectorSize - 1;
                return new PortalQuad([new(xMax, top, negativeZ), new(xMin, top, negativeZ), new(xMin, bottom, negativeZ), new(xMax, bottom, negativeZ)],
                    new VectorInt3(0, 0, 1));

            case PortalDirection.WallNegativeX:
                int negativeX = xMin + SectorSize - 1;
                return new PortalQuad([new(negativeX, bottom, zMin), new(negativeX, top, zMin), new(negativeX, top, zMax), new(negativeX, bottom, zMax)],
                    new VectorInt3(1, 0, 0));

            default:
                throw new ArgumentOutOfRangeException(nameof(portal), portal.Direction, "The portal is not on a wall.");
        }
    }

    /// <summary>
    /// Gets the planes of the open sectors of a floor or ceiling portal, in the unit of the rules, each with the rectangle of the sectors in it. Sectors
    /// are read row by row from negative Z, each row from negative X; a plane is listed where its first sector is read.
    /// </summary>
    /// <param name="room">The room that owns the portal.</param>
    /// <param name="portal">The portal, in the floor or the ceiling of the room.</param>
    public List<PortalPlaneArea> FloorCeilingPlanes(Room room, PortalInstance portal)
    {
        bool isCeiling = portal.Direction == PortalDirection.Ceiling;
        var planes = new List<PortalPlaneArea>();

        for (int z = portal.Area.Y0; z <= portal.Area.Y1; ++z)
        {
            for (int x = portal.Area.X0; x <= portal.Area.X1; ++x)
            {
                var position = new VectorInt2(x, z);
                Room.RoomConnectionType connection = isCeiling
                    ? room.GetCeilingRoomConnectionInfo(position, false).AnyType
                    : room.GetFloorRoomConnectionInfo(position, false).AnyType;

                if (connection == Room.RoomConnectionType.NoPortal)
                    continue;

                Sector sector = room.Sectors[x, z];
                SectorSurface surface = _rules.ToPlaneUnits(isCeiling ? sector.Ceiling : sector.Floor);

                foreach (PortalPlane plane in OpenPlanes(surface, x, z, connection))
                    Add(planes, x, z, plane);
            }
        }

        return planes;
    }

    /// <summary>
    /// Gets the quad of a floor or ceiling portal over a rectangle of sectors in one plane: the corners of the rectangle at the heights of the plane, and
    /// the normal of the plane, pointing up out of a floor and down out of a ceiling (into the room that owns the portal).
    /// </summary>
    /// <param name="room">The room that owns the portal.</param>
    /// <param name="planeArea">The plane, in the unit of the rules, and the rectangle of sectors.</param>
    /// <param name="isCeiling">Whether the portal is in the ceiling of the room.</param>
    public PortalQuad FloorCeilingQuad(Room room, PortalPlaneArea planeArea, bool isCeiling)
    {
        (PortalPlane plane, RectangleInt2 area) = planeArea;

        int xMin = area.X0 * SectorSize;
        int xMax = (area.X1 + 1) * SectorSize;
        int zMin = area.Y0 * SectorSize;
        int zMax = (area.Y1 + 1) * SectorSize;

        // Engine Y (down) of the plane at a grid corner of the rectangle; a ceiling portal lies one unit above the ceiling.
        int lift = isCeiling ? 1 : 0;
        int Y(int x, int z) => -_rules.ToWorldHeight(room, plane.EvaluateHeight(x, z)) - lift;

        int yAtXMinZMin = Y(area.X0, area.Y0);
        int yAtXMaxZMin = Y(area.X1 + 1, area.Y0);
        int yAtXMinZMax = Y(area.X0, area.Y1 + 1);
        int yAtXMaxZMax = Y(area.X1 + 1, area.Y1 + 1);

        VectorInt3[] vertices = isCeiling
            ? [new(xMax, yAtXMaxZMin, zMin), new(xMin, yAtXMinZMin, zMin), new(xMin, yAtXMinZMax, zMax), new(xMax, yAtXMaxZMax, zMax)]
            : [new(xMax, yAtXMaxZMax, zMax), new(xMin, yAtXMinZMax, zMax), new(xMin, yAtXMinZMin, zMin), new(xMax, yAtXMaxZMin, zMin)];

        // With engine Y down, (-SlopeX, -SectorLength, -SlopeZ) stands on the plane and points up, out of a floor; a ceiling portal points down.
        var upward = new VectorInt3(-plane.SlopeX, -_rules.SectorLength, -plane.SlopeZ);
        return new PortalQuad(vertices, Shortest(isCeiling ? -upward : upward));
    }

    // The planes of the open part of a sector: the plane of a sector that is one plane or the step half of a diagonal step, else the plane of each
    // triangle that the room connection opens.
    private static IEnumerable<PortalPlane> OpenPlanes(SectorSurface s, int x, int z, Room.RoomConnectionType connection)
    {
        bool full = connection == Room.RoomConnectionType.FullPortal;

        if (s.DiagonalSplit != DiagonalSplit.None)
        {
            var (heightAtXnZn, riseAlongX, riseAlongZ) = StepHalfShape.Plane(s);
            yield return new PortalPlane(x, heightAtXnZn, z, riseAlongX, riseAlongZ);
        }
        else if (s.IsQuad)
        {
            yield return new PortalPlane(x, s.XnZn, z, s.XpZn - s.XnZn, s.XnZp - s.XnZn);
        }
        else if (s.SplitDirectionIsXEqualsZ)
        {
            if (full || connection == Room.RoomConnectionType.TriangularPortalXnZp)
                yield return new PortalPlane(x, s.XnZn, z, s.XpZp - s.XnZp, s.XnZp - s.XnZn);

            if (full || connection == Room.RoomConnectionType.TriangularPortalXpZn)
                yield return new PortalPlane(x, s.XnZn, z, s.XpZn - s.XnZn, s.XpZp - s.XpZn);
        }
        else
        {
            if (full || connection == Room.RoomConnectionType.TriangularPortalXnZn)
                yield return new PortalPlane(x, s.XnZn, z, s.XpZn - s.XnZn, s.XnZp - s.XnZn);

            if (full || connection == Room.RoomConnectionType.TriangularPortalXpZp)
                yield return new PortalPlane(x + 1, s.XpZp, z + 1, s.XpZp - s.XnZp, s.XpZp - s.XpZn);
        }
    }

    // Grows the rectangle of an equal plane to hold the sector, or adds the plane with the sector as its rectangle.
    private static void Add(List<PortalPlaneArea> planes, int x, int z, PortalPlane plane)
    {
        for (int i = 0; i < planes.Count; ++i)
        {
            if (planes[i].Plane != plane)
                continue;

            RectangleInt2 area = planes[i].Area;
            planes[i] = new PortalPlaneArea(plane, new RectangleInt2(Math.Min(area.X0, x), Math.Min(area.Y0, z), Math.Max(area.X1, x), Math.Max(area.Y1, z)));
            return;
        }

        planes.Add(new PortalPlaneArea(plane, new RectangleInt2(x, z, x, z)));
    }

    // The lowest floor and the highest ceiling (world units, Y up) of the first sector inside this room and the first one inside the adjoining room along a
    // wall portal, at the two corners of each on the wall.
    private static (int Lowest, int Highest) WallOpening(Room room, PortalInstance portal)
    {
        Room adjoining = portal.AdjoiningRoom;
        int x0 = Math.Min(portal.Area.X0, portal.Area.X1);
        int x1 = Math.Max(portal.Area.X0, portal.Area.X1);
        int z0 = Math.Min(portal.Area.Y0, portal.Area.Y1);
        int z1 = Math.Max(portal.Area.Y0, portal.Area.Y1);
        int shiftX = room.Position.X - adjoining.Position.X;
        int shiftZ = room.Position.Z - adjoining.Position.Z;

        (RectangleInt2 inside, VectorInt2 adjoiningStart, SectorEdge[] edges, SectorEdge[] adjoiningEdges) = portal.Direction switch
        {
            PortalDirection.WallNegativeX => (new RectangleInt2(1, z0, 1, z1), new VectorInt2(adjoining.NumXSectors - 2, z0 + shiftZ),
                new[] { SectorEdge.XnZn, SectorEdge.XnZp }, new[] { SectorEdge.XpZn, SectorEdge.XpZp }),
            PortalDirection.WallPositiveX => (new RectangleInt2(room.NumXSectors - 2, z0, room.NumXSectors - 2, z1), new VectorInt2(1, z0 + shiftZ),
                new[] { SectorEdge.XpZp, SectorEdge.XpZn }, new[] { SectorEdge.XnZp, SectorEdge.XnZn }),
            PortalDirection.WallNegativeZ => (new RectangleInt2(x0, 1, x1, 1), new VectorInt2(x0 + shiftX, adjoining.NumZSectors - 2),
                new[] { SectorEdge.XnZn, SectorEdge.XpZn }, new[] { SectorEdge.XnZp, SectorEdge.XpZp }),
            PortalDirection.WallPositiveZ => (new RectangleInt2(x0, room.NumZSectors - 2, x1, room.NumZSectors - 2), new VectorInt2(x0 + shiftX, 1),
                new[] { SectorEdge.XpZp, SectorEdge.XnZp }, new[] { SectorEdge.XpZn, SectorEdge.XnZn }),
            _ => throw new ArgumentOutOfRangeException(nameof(portal), portal.Direction, "The portal is not on a wall.")
        };

        int lowest = int.MaxValue;
        int highest = int.MinValue;

        for (int z = inside.Y0; z <= inside.Y1; ++z)
        {
            for (int x = inside.X0; x <= inside.X1; ++x)
            {
                Sector sector = room.Sectors[x, z];
                Sector adjoiningSector = adjoining.Sectors[x - inside.X0 + adjoiningStart.X, z - inside.Y0 + adjoiningStart.Y];

                for (int i = 0; i < edges.Length; i++)
                {
                    int floor = Math.Min(sector.Floor.GetHeight(edges[i]) + room.WorldPos.Y, adjoiningSector.Floor.GetHeight(adjoiningEdges[i]) + adjoining.WorldPos.Y);
                    int ceiling = Math.Max(sector.Ceiling.GetHeight(edges[i]) + room.WorldPos.Y, adjoiningSector.Ceiling.GetHeight(adjoiningEdges[i]) + adjoining.WorldPos.Y);

                    lowest = Math.Min(lowest, Math.Min(floor, ceiling));
                    highest = Math.Max(highest, Math.Max(floor, ceiling));
                }
            }
        }

        return (lowest, highest);
    }

    // The same direction with the smallest whole numbers that halving reaches.
    private static VectorInt3 Shortest(VectorInt3 normal)
    {
        while (normal.X % 2 == 0 && normal.Y % 2 == 0 && normal.Z % 2 == 0)
            normal = new VectorInt3(normal.X / 2, normal.Y / 2, normal.Z / 2);

        return normal;
    }
}
