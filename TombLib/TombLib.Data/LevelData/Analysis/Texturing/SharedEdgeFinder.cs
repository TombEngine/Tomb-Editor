#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorEnums.Extensions;

namespace TombLib.LevelData.Analysis.Texturing;

/// <summary>
/// Finds where faces share a stretch of an edge, within a room and across rooms: two edges on one straight line that overlap, so a wall that meets a taller neighbor still counts
/// along the part they share.
/// </summary>
/// <remarks>
/// The corners of room geometry lie on whole world units, so a line is keyed exactly by its direction (divided by the greatest common divisor and pointed one way) and by the cross
/// product of a point of it with that direction, which is the same for every point of the line. The edges of one line are sorted along it and swept, so the search is near linear.
/// Faces meet only where it means the texture can run on: floors with floors, ceilings with ceilings, walls of one side with walls of the same side (side by side or stacked), and
/// walls at a corner. A room and its flip room never meet, because the game shows only one of them.
/// </remarks>
internal static class SharedEdgeFinder
{
    // The faces count as one surface when they lie on opposite sides of the edge within this angle: the cosine of 135 degrees between the two surfaces, or flatter.
    private const float FlatLimit = -0.7f;

    // The largest vertical part of the normal of a wall at a corner.
    private const float WallNormalLimit = 0.3f;

    /// <summary>
    /// Finds the shared edges of a list of faces.
    /// </summary>
    /// <param name="faces">The faces.</param>
    /// <returns>The shared stretches, each pair of faces once per line.</returns>
    public static IReadOnlyList<SharedEdge> Find(IReadOnlyList<TexturedFace> faces)
    {
        var lines = new Dictionary<LineKey, List<(FaceEdge Edge, long From, long To, VectorLong Start)>>();

        for (int index = 0; index < faces.Count; index++)
        {
            foreach (FaceEdge edge in OuterEdges(index, faces[index]))
            {
                var start = VectorLong.Round(faces[index].Corners[edge.From]);
                var end = VectorLong.Round(faces[index].Corners[edge.To]);

                if (LineKey.Of(start, end) is not { } key)
                    continue;

                long from = VectorLong.Dot(start, key.Direction);
                long to = VectorLong.Dot(end, key.Direction);

                if (!lines.TryGetValue(key, out var list))
                    lines.Add(key, list = []);

                list.Add((edge, Math.Min(from, to), Math.Max(from, to), from <= to ? start : end));
            }
        }

        var shared = new List<SharedEdge>();

        foreach ((LineKey key, var edges) in lines)
        {
            edges.Sort(static (first, second) => first.From.CompareTo(second.From));

            for (int i = 0; i < edges.Count; i++)
            {
                for (int j = i + 1; j < edges.Count && edges[j].From < edges[i].To; j++)
                {
                    (FaceEdge first, long firstFrom, long firstTo, VectorLong origin) = edges[i];
                    (FaceEdge second, long secondFrom, long secondTo, _) = edges[j];

                    if (first.Face == second.Face)
                        continue;

                    long from = Math.Max(firstFrom, secondFrom);
                    long to = Math.Min(firstTo, secondTo);

                    if (to <= from)
                        continue;

                    if (Classify(faces[first.Face], first, faces[second.Face], second) is not { } kind)
                        continue;

                    double scale = 1.0 / VectorLong.Dot(key.Direction, key.Direction);
                    Vector3 start = origin.ToVector3() + key.Direction.ToVector3() * (float)((from - firstFrom) * scale);
                    Vector3 end = origin.ToVector3() + key.Direction.ToVector3() * (float)((to - firstFrom) * scale);

                    shared.Add(new SharedEdge(first, second, start, end, kind));
                }
            }
        }

        return shared;
    }

    /// <summary>
    /// Gets the unit vector on the plane of the triangle of an edge that points from the edge into the triangle.
    /// </summary>
    /// <param name="face">The face.</param>
    /// <param name="edge">The edge.</param>
    /// <returns>The vector, or zero for a triangle without area.</returns>
    public static Vector3 Inward(TexturedFace face, FaceEdge edge)
    {
        Vector3 start = face.Corners[edge.From];
        Vector3 along = face.Corners[edge.To] - start;
        Vector3 toOpposite = face.Corners[edge.Opposite] - start;

        if (along.LengthSquared() == 0.0f)
            return Vector3.Zero;

        along = Vector3.Normalize(along);
        Vector3 inward = toOpposite - Vector3.Dot(toOpposite, along) * along;

        return inward.LengthSquared() == 0.0f ? Vector3.Zero : Vector3.Normalize(inward);
    }

    private static IEnumerable<FaceEdge> OuterEdges(int index, TexturedFace face)
    {
        foreach (int[] triangle in face.Triangles)
        {
            for (int k = 0; k < 3; k++)
            {
                int from = triangle[k];
                int to = triangle[(k + 1) % 3];

                // The diagonal between corners 1 and 3 splits a quad inside; it is no edge of the face.
                if (face.IsQuad && (from, to) is (1, 3) or (3, 1))
                    continue;

                yield return new FaceEdge(index, triangle, from, to, triangle[(k + 2) % 3]);
            }
        }
    }

    private static SharedEdgeKind? Classify(TexturedFace first, FaceEdge firstEdge, TexturedFace second, FaceEdge secondEdge)
    {
        if (first.Room.AlternateRoom == second.Room || first.Room.AlternateBaseRoom == second.Room)
            return null;

        Vector3 firstInward = Inward(first, firstEdge);
        Vector3 secondInward = Inward(second, secondEdge);

        if (firstInward == Vector3.Zero || secondInward == Vector3.Zero)
            return null;

        float facing = Vector3.Dot(firstInward, secondInward);
        SectorFace a = first.Identity.Face;
        SectorFace b = second.Identity.Face;

        if (a.IsFloor() || b.IsFloor() || a.IsCeiling() || b.IsCeiling())
            return a.IsFloor() == b.IsFloor() && a.IsCeiling() == b.IsCeiling() && facing <= FlatLimit ? SharedEdgeKind.Flat : null;

        if (a.GetDirection() == b.GetDirection())
            return facing <= FlatLimit ? SharedEdgeKind.Flat : null;

        Vector3 firstNormal = Vector3.Normalize(Vector3.Cross(firstInward, first.Corners[firstEdge.To] - first.Corners[firstEdge.From]));
        Vector3 secondNormal = Vector3.Normalize(Vector3.Cross(secondInward, second.Corners[secondEdge.To] - second.Corners[secondEdge.From]));
        bool upright = Math.Abs(firstNormal.Y) < WallNormalLimit && Math.Abs(secondNormal.Y) < WallNormalLimit;

        return upright && facing > FlatLimit && facing < WallNormalLimit ? SharedEdgeKind.Corner : null;
    }

    // A point or a direction on whole world units.
    private readonly record struct VectorLong(long X, long Y, long Z)
    {
        public static VectorLong Round(Vector3 value)
            => new((long)Math.Round(value.X), (long)Math.Round(value.Y), (long)Math.Round(value.Z));

        public static long Dot(VectorLong first, VectorLong second)
            => first.X * second.X + first.Y * second.Y + first.Z * second.Z;

        public static VectorLong Cross(VectorLong first, VectorLong second)
            => new(first.Y * second.Z - first.Z * second.Y, first.Z * second.X - first.X * second.Z, first.X * second.Y - first.Y * second.X);

        public Vector3 ToVector3()
            => new(X, Y, Z);
    }

    // A straight line: its reduced direction, pointing one way, and the cross product of any of its points with the direction.
    private readonly record struct LineKey(VectorLong Direction, VectorLong Moment)
    {
        public static LineKey? Of(VectorLong start, VectorLong end)
        {
            long dx = end.X - start.X;
            long dy = end.Y - start.Y;
            long dz = end.Z - start.Z;
            long divisor = Gcd(Gcd(Math.Abs(dx), Math.Abs(dy)), Math.Abs(dz));

            if (divisor == 0)
                return null;

            var direction = new VectorLong(dx / divisor, dy / divisor, dz / divisor);

            if (direction.X < 0 || (direction.X == 0 && (direction.Y < 0 || (direction.Y == 0 && direction.Z < 0))))
                direction = new VectorLong(-direction.X, -direction.Y, -direction.Z);

            return new LineKey(direction, VectorLong.Cross(start, direction));
        }

        private static long Gcd(long first, long second)
        {
            while (second != 0)
                (first, second) = (second, first % second);

            return first;
        }
    }
}
