#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using TombLib.LevelData.Analysis.Spatial;
using TombLib.Wad;

namespace TombLib.LevelData.Analysis;

/// <summary>
/// Finds the static meshes that look solid and are not: large ones without a collision box in a place where Lara walks. Grass, webs, curtains and signs enclose no space, and small things
/// enclose little, so they do not count.
/// </summary>
public sealed class WalkThroughStatics
{
    /// <summary>The volume from which a mesh is large, in cubic world units: a block of one and a half clicks, about a small wardrobe or a counter.</summary>
    public const float LeastVolume = 384.0f * 384.0f * 384.0f;

    // The engines take a box of this size or a smaller one as no box.
    private const float EmptyBoxSize = 8.0f;

    // Below this she steps over it or stands in it up to her ankles.
    private const float LowestObstacle = 128.0f;

    // The places of a long edge that are looked at, besides its first end.
    private const int StepsOfAnEdge = 8;

    private readonly LevelSpace _space;

    // The headroom of the level: from this height on she walks under it.
    private readonly float _highestObstacle;

    // Which world sectors have a room: most of a hill around the level is over none, and the other places are quick to pass over.
    private readonly Dictionary<VectorInt2, bool> _hasRoom = [];

    /// <summary>Initializes a new instance of the <see cref="WalkThroughStatics"/> class.</summary>
    /// <param name="level">The level, which the object reads as it is when a question is asked.</param>
    public WalkThroughStatics(Level level)
    {
        _space = new LevelSpace(level);
        _highestObstacle = MovementProfile.Of(level.Settings).Headroom;
    }

    /// <summary>Tells whether anything collides with a static mesh.</summary>
    /// <param name="wadStatic">The static mesh.</param>
    /// <returns><see langword="true"/> when it has a collision box with a size.</returns>
    public static bool HasCollision(WadStatic wadStatic)
        => wadStatic.CollisionBox.Size.Length() > EmptyBoxSize;

    /// <summary>Measures the space that the faces of a mesh enclose.</summary>
    /// <param name="mesh">The mesh.</param>
    /// <returns>The volume, in cubic world units; about 0 for flat and crossed faces, and nearly the full one for a body that lacks its bottom.</returns>
    public static float VolumeOf(WadMesh mesh)
    {
        // From the middle, so that the missing faces of an open mesh count little and the far origin of a mesh does not count at all.
        Vector3 middle = mesh.CalculateBoundingBox().Center;

        return MathF.Abs(TrianglesOf(mesh).Sum(triangle => Vector3.Dot(triangle.A - middle, Vector3.Cross(triangle.B - middle, triangle.C - middle)))) / 6.0f;
    }

    /// <summary>Tells whether a placed static mesh is in the way of Lara: whether some of it is in open space, no lower than her ankles and no higher than her head.</summary>
    /// <param name="instance">The placed static mesh.</param>
    /// <param name="mesh">Its mesh.</param>
    /// <returns><see langword="true"/> when she would walk into it.</returns>
    public bool IsInTheWay(StaticInstance instance, WadMesh mesh)
    {
        Matrix4x4 transform = instance.ObjectMatrix;

        return TrianglesOf(mesh).Any(triangle => IsEdgeInTheWay(triangle.A, triangle.B) || IsEdgeInTheWay(triangle.B, triangle.C) || IsEdgeInTheWay(triangle.C, triangle.A));

        bool IsEdgeInTheWay(Vector3 from, Vector3 to)
        {
            Vector3 start = Vector3.Transform(from, transform);
            Vector3 end = Vector3.Transform(to, transform);
            int steps = Vector3.DistanceSquared(start, end) > LowestObstacle * LowestObstacle ? StepsOfAnEdge : 1;

            for (int i = 0; i < steps; i++)
            {
                Vector3 point = Vector3.Lerp(start, end, (float)i / steps);

                if (HasRoom(point) && _space.Probe(point) is { Place: PointPlace.Open, Span: { } span } && IsInHerWay(point.Y - span.Floor))
                    return true;
            }

            return false;
        }

        bool IsInHerWay(float height)
            => height >= LowestObstacle && height < _highestObstacle;
    }

    private bool HasRoom(Vector3 point)
    {
        var sector = new VectorInt2((int)MathF.Floor(point.X / Level.SectorSizeUnit), (int)MathF.Floor(point.Z / Level.SectorSizeUnit));

        if (!_hasRoom.TryGetValue(sector, out bool hasRoom))
        {
            hasRoom = _space.CellsAt(sector).Any();
            _hasRoom.Add(sector, hasRoom);
        }

        return hasRoom;
    }

    private static IEnumerable<(Vector3 A, Vector3 B, Vector3 C)> TrianglesOf(WadMesh mesh)
    {
        List<Vector3> positions = mesh.VertexPositions;

        foreach (WadPolygon polygon in mesh.Polys)
        {
            if (!polygon.HasValidIndices(positions.Count))
                continue;

            yield return (positions[polygon.Index0], positions[polygon.Index1], positions[polygon.Index2]);

            if (!polygon.IsTriangle)
                yield return (positions[polygon.Index0], positions[polygon.Index2], positions[polygon.Index3]);
        }
    }
}
