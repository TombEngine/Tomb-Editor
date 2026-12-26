using System.Numerics;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorEnums.Extensions;
using TombLib.LevelData.SectorGeometry;

namespace TombLib.Data.Tests.Infrastructure;

/// <summary>
/// Compares the faces along the diagonal of a step whose halves cross with what the heights ask for. At every place between the two halves there is exactly one face: where the main half is on
/// its side of the step half the wall that every step has, cut by the extra splits and facing the step half, and beyond the crossing the reverse face, facing the main half.
/// </summary>
/// <remarks>The point where the halves cross is a fraction, so this looks at many points of the wall that are not on an edge, instead of at whole numbers as <see cref="WallCoverage"/>.</remarks>
internal static class CrossingStepCoverage
{
    private const int Places = 37;
    private const int HeightsAtAPlace = 23;

    // Points nearer to a line than this are left out: the drawn points are single precision numbers.
    private const float Tolerance = 0.1f;

    /// <summary>Gets whether the step half is past the main half at one end of a wall, so the halves cross or meet at the other end.</summary>
    /// <param name="wall">The heights of the wall, before they are normalized.</param>
    /// <param name="isFloor">Whether the step is on the floor.</param>
    public static bool Crosses(in SectorWallData wall, bool isFloor)
    {
        int atStart = isFloor ? wall.QA.StartY - wall.Start.MinY : wall.WS.StartY - wall.Start.MaxY;
        int atEnd = isFloor ? wall.QA.EndY - wall.End.MinY : wall.WS.EndY - wall.End.MaxY;

        return isFloor ? atStart < 0 != atEnd < 0 : atStart > 0 != atEnd > 0;
    }

    /// <summary>Finds the first fault of a wall, or <see langword="null"/>.</summary>
    /// <param name="wall">The heights of the wall, before they are normalized.</param>
    /// <param name="isFloor">Whether the step is on the floor.</param>
    /// <param name="faces">The drawn faces.</param>
    public static string? FindFault(SectorWallData wall, bool isFloor, IReadOnlyList<DrawnFace> faces)
    {
        if (faces.GroupBy(static face => face.Face).FirstOrDefault(static group => group.Count() > 1) is { } twice)
            return $"the face {twice.Key} is there twice";

        // The heights of a ceiling are turned over, so the main half is above the step half where the ordinary wall stands.
        int sign = isFloor ? 1 : -1;
        Vector2 step = sign * (isFloor ? new Vector2(wall.Start.MinY, wall.End.MinY) : new Vector2(wall.Start.MaxY, wall.End.MaxY));
        List<Vector2> lines = LinesOf(wall, isFloor, sign);

        for (int place = 0; place < Places; place++)
        {
            float along = (place + 0.5f) / Places;
            float[] heights = [.. lines.Select(line => HeightAt(line, along))];
            float stepHeight = HeightAt(step, along);
            float low = Math.Min(stepHeight, heights[^1]) - 100.0f;
            float high = Math.Max(stepHeight, heights[0]) + 100.0f;

            for (int i = 0; i < HeightsAtAPlace; i++)
            {
                float height = low + ((high - low) * (i + 0.5f) / HeightsAtAPlace);

                if (heights.Append(stepHeight).Any(line => Math.Abs(line - height) < Tolerance))
                    continue;

                SectorFace? expected = FaceAt(heights, stepHeight, height, isFloor);
                SectorFace[] found = [.. faces.Where(face => IsIn(face, wall, along, sign * height)).Select(static face => face.Face)];

                if (!found.SequenceEqual(expected is { } one ? [one] : []))
                    return $"[{string.Join(", ", found)}] instead of [{expected}] at {along} of the way, {sign * height} high";
            }
        }

        foreach (DrawnFace face in faces)
        {
            if (FindWrongTurn(face, wall) is { } fault)
                return fault;
        }

        return null;
    }

    private static List<Vector2> LinesOf(in SectorWallData wall, bool isFloor, int sign)
    {
        var lines = new List<Vector2> { sign * (isFloor ? new Vector2(wall.QA.StartY, wall.QA.EndY) : new Vector2(wall.WS.StartY, wall.WS.EndY)) };

        foreach (WallSplitData split in isFloor ? wall.ExtraFloorSplits : wall.ExtraCeilingSplits)
        {
            Vector2 line = sign * new Vector2(split.StartY, split.EndY);
            lines.Add(line.X > lines[^1].X || line.Y > lines[^1].Y ? lines[^1] : line);
        }

        return lines;
    }

    private static SectorFace? FaceAt(float[] lines, float step, float height, bool isFloor)
    {
        if (height > lines[0])
            return height < step ? (isFloor ? SectorFace.Wall_Diagonal_QA_Reverse : SectorFace.Wall_Diagonal_WS_Reverse) : null;

        if (height < step)
            return null;

        int last = Array.FindLastIndex(lines, line => height < line);

        if (last == 0)
            return isFloor ? SectorFace.Wall_Diagonal_QA : SectorFace.Wall_Diagonal_WS;

        return isFloor
            ? SectorFaceExtensions.GetExtraFloorSplitFace(Direction.Diagonal, last - 1)
            : SectorFaceExtensions.GetExtraCeilingSplitFace(Direction.Diagonal, last - 1);
    }

    private static bool IsIn(DrawnFace face, in SectorWallData wall, float along, float height)
    {
        for (int i = 0; i < face.Points.Length; i += 3)
        {
            Vector2 point = new(along, height);
            Vector2 p0 = OnWall(face.Points[i], wall), p1 = OnWall(face.Points[i + 1], wall), p2 = OnWall(face.Points[i + 2], wall);
            float side0 = Turn(p0, p1, point), side1 = Turn(p1, p2, point), side2 = Turn(p2, p0, point);

            if ((side0 >= 0 && side1 >= 0 && side2 >= 0) || (side0 <= 0 && side1 <= 0 && side2 <= 0))
                return true;
        }

        return false;
    }

    // A wall turns clockwise as seen from the front, with its start on the left; the reverse face is seen from the other side.
    private static string? FindWrongTurn(DrawnFace face, in SectorWallData wall)
    {
        for (int i = 0; i < face.Points.Length; i += 3)
        {
            float turn = Turn(OnWall(face.Points[i], wall), OnWall(face.Points[i + 1], wall), OnWall(face.Points[i + 2], wall));

            if (turn == 0.0f || turn > 0.0f != face.Face.IsReverseDiagonal())
                return $"the face {face.Face} is flat, twisted or turned round";
        }

        return null;
    }

    // A point as its part of the way from the start of the wall to the end, and its height.
    private static Vector2 OnWall(Vector3 point, in SectorWallData wall)
        => new(((point.X / Level.SectorSizeUnit) - wall.Start.X) / (wall.End.X - wall.Start.X), point.Y);

    private static float Turn(Vector2 a, Vector2 b, Vector2 c)
        => ((b.X - a.X) * (c.Y - a.Y)) - ((c.X - a.X) * (b.Y - a.Y));

    private static float HeightAt(Vector2 line, float along)
        => line.X + ((line.Y - line.X) * along);
}
