using System;
using System.Collections.Generic;
using System.Numerics;
using TombEditor.Pathfinding;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.Analysis;
using TombLib.LevelData.Analysis.Spatial;
using TombLib.LevelData.SectorEnums;

namespace TombEditor.Rendering.DirectionMarks;

/// <summary>A triangle of a floor in the space of its sector, and what leads from there to the space of the level.</summary>
/// <param name="Triangle">The triangle.</param>
/// <param name="Offset">What is added to its corners.</param>
internal readonly record struct FloorPiece(FloorPolygon Triangle, Vector3 Offset);

/// <summary>
/// Goes along straight lines over the floor, through doorways and down to the rooms below, and keeps the triangles that it comes over. A line ends in front of a wall, a step up and an edge that is
/// deeper than a click.
/// </summary>
/// <param name="space">The rooms, with the flip maps that are on.</param>
/// <param name="room">The room that the lines start in.</param>
internal sealed class FloorPath(LevelSpace space, Room room)
{
    // Heights that differ by less than this belong to one floor.
    private const float Flush = 1.0f;

    // The heights at the ends of a piece of a line are read this far inside it, so the diagonal and the border of the sector do not decide.
    private const float Inside = 0.05f;

    private readonly Dictionary<(RoomCell Cell, SectorEdge Corner), FloorPiece> _pieces = [];

    /// <summary>Gets the triangles that the lines came over.</summary>
    public IReadOnlyCollection<FloorPiece> Pieces => _pieces.Values;

    /// <summary>Goes along a line.</summary>
    /// <param name="start">Where it starts, in X and Z of the room.</param>
    /// <param name="direction">Its direction, with a length of 1.</param>
    /// <param name="length">How far it goes at the most.</param>
    /// <returns>How far the floor goes.</returns>
    public float Go(Vector2 start, Vector2 direction, float length)
    {
        Room current = room;
        float? height = null;
        float from = 0.0f;

        foreach (float to in GetCrossings(start, direction, length))
        {
            if (to - from <= Inside * 2.0f)
                continue;

            Vector2 middle = start + (direction * ((from + to) * 0.5f));
            var sector = new VectorInt2((int)MathF.Floor(middle.X / Level.SectorSizeUnit), (int)MathF.Floor(middle.Y / Level.SectorSizeUnit));
            Vector2 fraction = GetFraction(middle);

            // Behind a doorway the way goes on in the next room.
            VectorInt2 local = sector + room.SectorPos - current.SectorPos;

            if (current.GetSectorTry(local)?.WallPortal is { IsTraversable: false } || space.CellOf(current, local.X, local.Y) is not { } cell || cell.IsSolidAt(fraction.X, fraction.Y))
                return from;

            current = cell.Room;
            RoomCell below = space.ColumnAt(cell, fraction.X, fraction.Y).FloorCell;

            if (below.IsSolidAt(fraction.X, fraction.Y))
                return from;

            float next = GetHeight(from + Inside);

            if (height is { } before && (next > before + Flush || next < before - Level.FullClickHeight - Flush))
                return from;

            Keep(below, fraction);
            height = GetHeight(to - Inside);
            from = to;

            Vector2 GetFraction(Vector2 point)
                => (point / Level.SectorSizeUnit) - new Vector2(sector.X, sector.Y);

            float GetHeight(float distance)
            {
                Vector2 place = GetFraction(start + (direction * distance));
                return below.FloorAt(place.X, place.Y);
            }
        }

        return length;
    }

    private void Keep(RoomCell cell, Vector2 fraction)
    {
        var surface = cell.Sector.GetCollisionSurface(floor: true);
        (SectorEdge first, SectorEdge second) = FloorTriangles.CornersOf(surface);
        SectorEdge corner = SurfaceShape.IsOnSideOf(first, fraction.X, fraction.Y) ? first : second;

        if (!_pieces.ContainsKey((cell, corner)))
            _pieces.Add((cell, corner), new FloorPiece(FloorTriangles.At(surface, corner), cell.Room.WorldPos + (new Vector3(cell.X, 0.0f, cell.Z) * Level.SectorSizeUnit)));
    }

    // Where the line goes over a border or one of the two diagonals of a sector, from near to far, and its end. A floor changes only there, also where a portal opens one half of a sector.
    private static List<float> GetCrossings(Vector2 start, Vector2 direction, float length)
    {
        List<float> crossings = [length];

        Add(start.X, direction.X);
        Add(start.Y, direction.Y);
        Add(start.X - start.Y, direction.X - direction.Y);
        Add(start.X + start.Y, direction.X + direction.Y);
        crossings.Sort();

        return crossings;

        // The borders are where X or Z is a multiple of the size of a sector, and the diagonals where their difference or their sum is one.
        void Add(float value, float growth)
        {
            if (growth == 0.0f)
                return;

            float end = value + (growth * length);
            int last = (int)MathF.Floor(MathF.Max(value, end) / Level.SectorSizeUnit);

            for (int i = (int)MathF.Ceiling(MathF.Min(value, end) / Level.SectorSizeUnit); i <= last; i++)
                crossings.Add(((i * Level.SectorSizeUnit) - value) / growth);
        }
    }
}
