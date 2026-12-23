using System.Numerics;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorGeometry;

namespace TombLib.Data.Tests.Infrastructure;

/// <summary>A drawn wall face: its triangles, each with three corners in the order they are drawn.</summary>
internal readonly record struct DrawnFace(SectorFace Face, Vector3[] Points)
{
    public static DrawnFace Of(SectorFaceData face)
        => new(face.Face, face.P3 is { } p3 ? [face.P0, face.P1, face.P2, face.P0, face.P2, p3] : [face.P0, face.P1, face.P2]);
}

/// <summary>
/// Compares the faces of a wall with what the heights ask for. Inside the opening between the floor and the ceiling in front of the wall, every solid point has exactly one face and
/// every open point has none; no face is twisted, turned round, without an area or there twice. Faces may go on outside the opening, where the floor and the ceiling hide them.
/// </summary>
/// <remarks>
/// Every height is a straight line from one end of the wall to the other. The crossings of these lines cut the wall into strips, and the lines cut each strip into areas in which no
/// answer changes, so one point for each area tests all of the wall. The points are whole-number fractions, so nothing is rounded and no tolerance is needed.
/// </remarks>
internal static class WallCoverage
{
    private readonly record struct Line(long Start, long End);
    private readonly record struct Area(SectorFace Face, Line Top, Line Bottom);

    // A place along the wall as a fraction: 0 at the start, 1 at the end.
    private readonly record struct Place(long Numerator, long Denominator);

    /// <summary>Finds the first fault of a wall.</summary>
    /// <param name="wall">The heights of the wall, before they are normalized.</param>
    /// <param name="kind">What the wall stands for, which says where it is solid.</param>
    /// <param name="faces">The drawn faces.</param>
    /// <returns>The fault in words, or <see langword="null"/> when the wall is right.</returns>
    public static string? FindFault(in SectorWallData wall, WallKind kind, IReadOnlyList<DrawnFace> faces)
    {
        var areas = new Area[faces.Count];

        for (int i = 0; i < faces.Count; i++)
        {
            if (FindShapeFault(wall, faces[i]) is { } fault)
                return fault;

            areas[i] = AreaOf(wall, faces[i]);

            for (int other = 0; other < i; other++)
            {
                if (areas[other].Face == areas[i].Face)
                    return $"the face {areas[i].Face} is there twice";
            }
        }

        return FindCoverageFault(wall, kind, areas);
    }

    // Each triangle has an area and turns clockwise as seen from the front, with the start of the wall on the left. The two triangles of a twisted quad turn in different directions.
    private static string? FindShapeFault(in SectorWallData wall, DrawnFace face)
    {
        for (int i = 0; i < face.Points.Length; i += 3)
        {
            int along0 = PlaceOf(wall, face.Points[i]), along1 = PlaceOf(wall, face.Points[i + 1]), along2 = PlaceOf(wall, face.Points[i + 2]);
            float up1 = face.Points[i + 1].Y - face.Points[i].Y, up2 = face.Points[i + 2].Y - face.Points[i].Y;
            float turn = ((along1 - along0) * up2) - ((along2 - along0) * up1);

            if (turn == 0.0f)
                return $"the face {face.Face} has a triangle without an area";

            if (turn > 0.0f)
                return $"the face {face.Face} is twisted or turned round";
        }

        return null;
    }

    private static int PlaceOf(in SectorWallData wall, Vector3 point)
    {
        if (IsAt(point, wall.Start))
            return 0;

        return IsAt(point, wall.End) ? 1 : throw new AssertFailedException($"The point {point} is at neither end of the wall.");
    }

    private static bool IsAt(Vector3 point, in WallEndData end)
        => point.X == end.X * Level.SectorSizeUnit && point.Z == end.Z * Level.SectorSizeUnit;

    private static Area AreaOf(in SectorWallData wall, DrawnFace face)
    {
        long startTop = long.MinValue, endTop = long.MinValue, startBottom = long.MaxValue, endBottom = long.MaxValue;

        foreach (Vector3 point in face.Points)
        {
            var height = (long)point.Y;

            if (IsAt(point, wall.Start))
            {
                startTop = Math.Max(startTop, height);
                startBottom = Math.Min(startBottom, height);
            }
            else
            {
                endTop = Math.Max(endTop, height);
                endBottom = Math.Min(endBottom, height);
            }
        }

        return new Area(face.Face, new Line(startTop, endTop), new Line(startBottom, endBottom));
    }

    private static string? FindCoverageFault(in SectorWallData wall, WallKind kind, Area[] areas)
    {
        var floor = new Line(wall.Start.MinY, wall.End.MinY);
        var ceiling = new Line(wall.Start.MaxY, wall.End.MaxY);
        var qa = new Line(wall.QA.StartY, wall.QA.EndY);
        var ws = new Line(wall.WS.StartY, wall.WS.EndY);

        var lines = new List<Line>(4 + (areas.Length * 2)) { floor, ceiling, qa, ws };

        foreach (Area area in areas)
        {
            if (!lines.Contains(area.Top))
                lines.Add(area.Top);

            if (!lines.Contains(area.Bottom))
                lines.Add(area.Bottom);
        }

        List<Place> crossings = CrossingsOf(lines);
        Span<long> heights = stackalloc long[lines.Count];

        for (int i = 0; i + 1 < crossings.Count; i++)
        {
            Place place = Between(crossings[i], crossings[i + 1]);

            for (int line = 0; line < lines.Count; line++)
                heights[line] = HeightAt(lines[line], place);

            heights.Sort();

            for (int height = 0; height + 1 < heights.Length; height++)
            {
                if (heights[height] == heights[height + 1])
                    continue;

                // Twice the height, so that the middle between two lines stays a whole number.
                long middle = heights[height] + heights[height + 1];

                if (middle < 2 * HeightAt(floor, place) || middle > 2 * HeightAt(ceiling, place))
                    continue;

                bool belowFloor = middle < 2 * HeightAt(qa, place);
                bool aboveCeiling = middle > 2 * HeightAt(ws, place);

                if (FindFaultAt(kind, areas, place, middle, IsSolid(kind, belowFloor, aboveCeiling)) is { } fault)
                    return fault;
            }
        }

        return null;
    }

    private static bool IsSolid(WallKind kind, bool belowFloor, bool aboveCeiling) => kind switch
    {
        WallKind.SolidWall or WallKind.DiagonalWall => true,
        WallKind.DiagonalFloorStep => belowFloor,
        WallKind.DiagonalCeilingStep => aboveCeiling,
        _ => belowFloor || aboveCeiling
    };

    private static string? FindFaultAt(WallKind kind, Area[] areas, Place place, long doubledHeight, bool isSolid)
    {
        var found = new List<SectorFace>();

        foreach (Area area in areas)
        {
            if (doubledHeight > 2 * HeightAt(area.Bottom, place) && doubledHeight < 2 * HeightAt(area.Top, place))
                found.Add(area.Face);
        }

        if (found.Count == (isSolid ? 1 : 0))
            return null;

        double fraction = (double)place.Numerator / place.Denominator;
        double clicks = doubledHeight / 2.0 / place.Denominator / Clicks.ToWorld(1);
        string where = FormattableString.Invariant($"at {fraction:0.##} of the way from the start to the end, {clicks:0.##} clicks high ({kind})");

        if (found.Count == 0)
            return $"a hole {where}";

        return isSolid ? $"the faces {string.Join(" and ", found)} in one place {where}" : $"the face {string.Join(" and ", found)} where the wall is open {where}";
    }

    // The ends of the wall and every place where two lines cross, in order and each once.
    private static List<Place> CrossingsOf(List<Line> lines)
    {
        var places = new List<Place> { new(0, 1), new(1, 1) };

        for (int first = 0; first < lines.Count; first++)
        {
            for (int second = first + 1; second < lines.Count; second++)
            {
                long atStart = lines[first].Start - lines[second].Start;
                long atEnd = lines[first].End - lines[second].End;

                if (Math.Sign(atStart) * Math.Sign(atEnd) < 0)
                    places.Add(new Place(Math.Abs(atStart), Math.Abs(atStart) + Math.Abs(atEnd)));
            }
        }

        places.Sort(static (left, right) => (left.Numerator * right.Denominator).CompareTo(right.Numerator * left.Denominator));

        for (int i = places.Count - 1; i > 0; i--)
        {
            if (places[i].Numerator * places[i - 1].Denominator == places[i - 1].Numerator * places[i].Denominator)
                places.RemoveAt(i);
        }

        return places;
    }

    // The fraction between two others whose parts are the sums of theirs.
    private static Place Between(Place left, Place right)
        => new(left.Numerator + right.Numerator, left.Denominator + right.Denominator);

    // The height of a line at a place, times the denominator of the place.
    private static long HeightAt(Line line, Place place)
        => (line.Start * (place.Denominator - place.Numerator)) + (line.End * place.Numerator);
}
