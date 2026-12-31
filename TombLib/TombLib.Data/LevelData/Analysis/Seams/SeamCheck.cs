#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorEnums.Extensions;
using TombLib.LevelData.SectorStructs;
using TombLib.Utils;

namespace TombLib.LevelData.Analysis.Seams;

/// <summary>
/// Finds the T-junctions of the room geometry that the editor builds and the level compilers write (<see cref="Room.Drawn"/>): a corner of a face that lies inside a
/// vertical edge of another face instead of on one of its corners, within a room and across its portals.
/// </summary>
/// <remarks>
/// <para>
/// Every corner of the sector geometry stands on a corner of the sector grid, so an edge between two different grid corners has no grid corner inside it, and only a
/// vertical edge (the side of a wall face) can hold the corner of another face. The check gathers the corners and the vertical edges of each vertical line of the grid and
/// reports every edge that a corner of another face splits. A finding belongs to the face whose edge is split, since that face needs the fix.
/// </para>
/// <para>
/// Across a portal, the corners of the room on the other side count where they lie on the area of the portal (its border lines included), so rooms that only overlap
/// in space do not report each other. A flip room is checked against the flip rooms of its neighbours, as the editor builds it. A hidden room and the faces that are
/// textured invisible are left out, because the compilers do not write them; faces with no texture yet are checked.
/// </para>
/// </remarks>
public static class SeamCheck
{
    /// <summary>Finds the T-junctions of every room of a level, the rooms in the order of their slots.</summary>
    /// <param name="level">The level.</param>
    /// <returns>The findings, of which those of a room are looked for when they are asked for.</returns>
    public static IEnumerable<SeamFinding> Check(Level level)
        => level.Rooms.Where(static room => room is not null).SelectMany(Check);

    /// <summary>
    /// Finds the T-junctions whose split edge belongs to a room: inside the room, and against the corners of the rooms beyond its portals. A hidden room has none.
    /// </summary>
    /// <param name="room">The room.</param>
    /// <returns>The findings, by sector (X, then Z), then by face and corner.</returns>
    public static IReadOnlyList<SeamFinding> Check(Room room)
    {
        if (room.Properties.Hidden)
            return [];

        var lines = new Dictionary<LineKey, Line>();
        AddFaces(room, lines, withEdges: true, window: null);

        foreach ((Room neighbour, Window window) in PortalWindows(room))
            AddFaces(neighbour, lines, withEdges: false, window);

        return Collect(room, lines);
    }

    /// <summary>
    /// Gets the rooms beyond the portals of a room, as the editor builds the room: a flip room sees the flip rooms of its neighbours. The findings of the room depend on
    /// these rooms; a hidden one is listed too, though the check leaves its faces out.
    /// </summary>
    /// <param name="room">The room.</param>
    /// <returns>The rooms, each once.</returns>
    public static IReadOnlyList<Room> Neighbours(Room room)
        => [.. room.Portals.Select(portal => Beyond(room, portal)).Distinct()];

    private static Room Beyond(Room room, PortalInstance portal)
    {
        Room adjoining = portal.AdjoiningRoom;

        return room.IsAlternate && adjoining.AlternateRoom is not null ? adjoining.AlternateRoom : adjoining;
    }

    private static IEnumerable<(Room Neighbour, Window Window)> PortalWindows(Room room)
    {
        foreach (PortalInstance portal in room.Portals)
        {
            Room neighbour = Beyond(room, portal);

            if (neighbour.Properties.Hidden)
                continue;

            int sector = (int)Level.SectorSizeUnit;
            RectangleInt2 area = portal.Area;

            yield return (neighbour, new Window(
                (room.Position.X + area.X0) * sector,
                (room.Position.Z + area.Y0) * sector,
                (room.Position.X + area.X1 + 1) * sector,
                (room.Position.Z + area.Y1 + 1) * sector));
        }
    }

    // Adds the corners of the visible triangles of a room in world units and, for the room under check, their vertical edges.
    private static void AddFaces(Room room, Dictionary<LineKey, Line> lines, bool withEdges, Window? window)
    {
        RoomFaces faces = room.Drawn;
        VectorInt3 offset = room.WorldPos;

        foreach ((RoomFace drawn, int vertex) in faces.GetTriangles())
        {
            // A finding names the sector of the face.
            if (faces.TextureOf(drawn).Texture is TextureInvisible || !drawn.Id.TryGetSector(out SectorFaceIdentity identity))
                continue;

            var face = new SeamFace(room, identity.Position, identity.Face);
            Point a = Point.Of(faces.Positions[vertex], offset);
            Point b = Point.Of(faces.Positions[vertex + 1], offset);
            Point c = Point.Of(faces.Positions[vertex + 2], offset);
            ReadOnlySpan<Point> points = [a, b, c];

            for (int i = 0; i < points.Length; i++)
            {
                if (window is not { } bounds || bounds.Contains(Point.Of(faces.SectorPositionOf(vertex + i), offset)))
                    LineAt(lines, points[i]).Corners.Add(new Corner(points[i].Y, face));
            }

            if (!withEdges)
                continue;

            AddEdge(lines, a, b, face);
            AddEdge(lines, b, c, face);
            AddEdge(lines, c, a, face);
        }
    }

    private static void AddEdge(Dictionary<LineKey, Line> lines, Point from, Point to, SeamFace face)
    {
        if (from.X != to.X || from.Z != to.Z || from.Y == to.Y)
            return;

        LineAt(lines, from).Edges.Add(new Edge(Math.Min(from.Y, to.Y), Math.Max(from.Y, to.Y), face));
    }

    private static Line LineAt(Dictionary<LineKey, Line> lines, Point point)
    {
        var key = new LineKey(point.X, point.Z);

        if (!lines.TryGetValue(key, out Line? line))
            lines.Add(key, line = new Line());

        return line;
    }

    private static IReadOnlyList<SeamFinding> Collect(Room room, Dictionary<LineKey, Line> lines)
    {
        var findings = new Dictionary<(SeamFace Face, LineKey Line), SeamFinding>();

        foreach ((LineKey key, Line line) in lines)
        {
            foreach (Edge edge in line.Edges)
            {
                int[] heights = [.. line.Corners
                    .Where(corner => corner.Y > edge.Bottom && corner.Y < edge.Top && corner.Face != edge.Face)
                    .Select(static corner => corner.Y)
                    .Distinct()
                    .Order()];

                if (heights.Length == 0 || findings.ContainsKey((edge.Face, key)))
                    continue;

                findings.Add((edge.Face, key), Finding(room, key, edge, heights, line.Corners));
            }
        }

        return [.. findings.Values
            .OrderBy(static finding => finding.Sector.X)
            .ThenBy(static finding => finding.Sector.Y)
            .ThenBy(static finding => finding.Face)
            .ThenBy(static finding => finding.Corner)];
    }

    private static SeamFinding Finding(Room room, LineKey key, Edge edge, int[] heights, List<Corner> corners)
    {
        int roomY = room.WorldPos.Y;

        SeamFace[] meeting = [.. corners
            .Where(corner => heights.Contains(corner.Y) && corner.Face != edge.Face)
            .Select(static corner => corner.Face)
            .Distinct()];

        // The walls that end at the junction are the faces beside the split edge; a floor or a ceiling only touches it at a point.
        if (meeting.Any(static face => face.Face.IsWall()))
            meeting = [.. meeting.Where(static face => face.Face.IsWall())];

        return new SeamFinding(
            room,
            edge.Face.Sector,
            edge.Face.Face,
            CornerOf(room, key, edge.Face.Sector),
            edge.Bottom - roomY,
            edge.Top - roomY,
            [.. heights.Select(height => height - roomY)],
            meeting);
    }

    private static SectorEdge CornerOf(Room room, LineKey key, VectorInt2 sector)
    {
        int size = (int)Level.SectorSizeUnit;
        bool positiveX = key.X / size - room.Position.X > sector.X;
        bool positiveZ = key.Z / size - room.Position.Z > sector.Y;

        return (positiveX, positiveZ) switch
        {
            (false, true) => SectorEdge.XnZp,
            (true, true) => SectorEdge.XpZp,
            (true, false) => SectorEdge.XpZn,
            _ => SectorEdge.XnZn
        };
    }

    private readonly record struct LineKey(int X, int Z);

    private readonly record struct Corner(int Y, SeamFace Face);

    private readonly record struct Edge(int Bottom, int Top, SeamFace Face);

    private sealed class Line
    {
        public List<Corner> Corners { get; } = [];

        public List<Edge> Edges { get; } = [];
    }

    // A point of the geometry in whole world units. Only the point where the halves of a diagonal step cross has fractions, and it is on no vertical edge.
    private readonly record struct Point(int X, int Y, int Z)
    {
        public static Point Of(Vector3 local, VectorInt3 offset)
            => new((int)MathF.Round(local.X) + offset.X, (int)MathF.Round(local.Y) + offset.Y, (int)MathF.Round(local.Z) + offset.Z);
    }

    // The area of a portal in world units on X and Z, its border lines included.
    private readonly record struct Window(int X0, int Z0, int X1, int Z1)
    {
        public bool Contains(Point point)
            => point.X >= X0 && point.X <= X1 && point.Z >= Z0 && point.Z <= Z1;
    }
}
