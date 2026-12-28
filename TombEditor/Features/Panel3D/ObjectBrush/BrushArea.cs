#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using TombLib;
using TombLib.LevelData;

namespace TombEditor.Features.Panel3D.ObjectBrush;

/// <summary>
/// The area under the object brush: what lies in it, how many objects it takes and where they can go. Places are seen from above, X and Z in the coordinates of one room.
/// </summary>
/// <param name="Center">The middle of the area.</param>
/// <param name="Radius">The radius of the circle, or half the side of the square, in world units.</param>
/// <param name="Shape">The shape of the area.</param>
internal readonly record struct BrushArea(Vector2 Center, float Radius, ObjectBrushShape Shape)
{
    private const float MinDensity = 0.01f;

    /// <summary>Gets how many objects an area takes, one at least.</summary>
    /// <param name="radius">The radius of the area, in world units.</param>
    /// <param name="density">The number of objects for each sector.</param>
    /// <param name="shape">The shape of the area.</param>
    /// <returns>The number of objects.</returns>
    public static int GetObjectCount(float radius, float density, ObjectBrushShape shape)
    {
        float sectors = radius / Level.SectorSizeUnit;
        float size = shape == ObjectBrushShape.Circle ? (float)(Math.PI * sectors * sectors) : 2 * sectors * (2 * sectors);

        return Math.Max(1, (int)Math.Round(size * density));
    }

    /// <summary>Gets the side of the square that each object has for itself.</summary>
    /// <param name="density">The number of objects for each sector.</param>
    /// <returns>The side, in world units.</returns>
    public static float GetCellSize(float density)
        => Level.SectorSizeUnit / (float)Math.Sqrt(Math.Max(MinDensity, density));

    /// <summary>Gets one random place in each cell of a grid over a rectangle.</summary>
    /// <param name="min">The corner of the rectangle with the smallest coordinates.</param>
    /// <param name="max">The corner of the rectangle with the largest coordinates.</param>
    /// <param name="cellSize">The side of a cell, in world units.</param>
    /// <param name="random">The random source.</param>
    /// <returns>The places. The ones at the edge can be outside the rectangle.</returns>
    public static IEnumerable<Vector2> Scatter(Vector2 min, Vector2 max, float cellSize, Random random)
    {
        int lastX = (int)Math.Ceiling(max.X / cellSize);
        int lastZ = (int)Math.Ceiling(max.Y / cellSize);

        for (int x = (int)Math.Floor(min.X / cellSize); x <= lastX; x++)
        {
            for (int z = (int)Math.Floor(min.Y / cellSize); z <= lastZ; z++)
                yield return new Vector2((x + (float)random.NextDouble()) * cellSize, (z + (float)random.NextDouble()) * cellSize);
        }
    }

    /// <summary>Gets whether a place is nearer to one of others than a distance.</summary>
    /// <param name="place">The place.</param>
    /// <param name="others">The other places.</param>
    /// <param name="distanceSquared">The square of the distance.</param>
    /// <returns>Whether one of the others is too near.</returns>
    public static bool IsNear(Vector2 place, List<Vector2> others, float distanceSquared)
    {
        foreach (Vector2 other in others)
        {
            if (Vector2.DistanceSquared(other, place) < distanceSquared)
                return true;
        }

        return false;
    }

    /// <summary>Gets whether a place is in the area.</summary>
    /// <param name="place">The place.</param>
    /// <returns>Whether it is in the area or on its edge.</returns>
    public bool Contains(Vector2 place)
    {
        Vector2 way = place - Center;

        return Shape == ObjectBrushShape.Circle
            ? way.LengthSquared() <= Radius * Radius
            : Math.Abs(way.X) <= Radius && Math.Abs(way.Y) <= Radius;
    }

    /// <summary>Counts the places in the area.</summary>
    /// <param name="places">The places.</param>
    /// <returns>The number of places in the area.</returns>
    public int Count(List<Vector2> places)
    {
        int count = 0;

        foreach (Vector2 place in places)
        {
            if (Contains(place))
                count++;
        }

        return count;
    }

    /// <summary>Gets one random place in the area for each cell of its objects.</summary>
    /// <param name="density">The number of objects for each sector.</param>
    /// <param name="random">The random source.</param>
    /// <returns>The places in the area.</returns>
    public IEnumerable<Vector2> Scatter(float density, Random random)
        => density > 0.0f ? Scatter(Center - new Vector2(Radius), Center + new Vector2(Radius), GetCellSize(density), random).Where(Contains) : [];

    /// <summary>Gets whether an object reaches into the area with the box around it. For a square area the rectangle around the turned box counts.</summary>
    /// <param name="place">The place of the object.</param>
    /// <param name="rotation">The rotation of the object, in degrees.</param>
    /// <param name="scale">The scale of the object.</param>
    /// <param name="box">The box around the object, or <see langword="null"/> when only its place counts.</param>
    /// <returns>Whether the object is in the area.</returns>
    public bool Touches(Vector2 place, float rotation, float scale, BoundingBox? box)
    {
        if (box is not { } bounds || scale <= 0.0f)
            return Contains(place);

        float middleX = (bounds.Minimum.X + bounds.Maximum.X) * 0.5f * scale;
        float middleZ = (bounds.Minimum.Z + bounds.Maximum.Z) * 0.5f * scale;
        float halfWidth = (bounds.Maximum.X - bounds.Minimum.X) * 0.5f * scale;
        float halfDepth = (bounds.Maximum.Z - bounds.Minimum.Z) * 0.5f * scale;

        float angle = rotation * (float)(Math.PI / 180.0);
        float cos = (float)Math.Cos(angle);
        float sin = (float)Math.Sin(angle);

        float boxX = place.X + middleX * cos + middleZ * sin;
        float boxZ = place.Y - middleX * sin + middleZ * cos;

        if (Shape == ObjectBrushShape.Circle)
        {
            // The middle of the brush as the box sees it, and the point of the box that is nearest to it.
            float wayX = Center.X - boxX;
            float wayZ = Center.Y - boxZ;
            float localX = wayX * cos - wayZ * sin;
            float localZ = wayX * sin + wayZ * cos;
            float outsideX = localX - Math.Max(-halfWidth, Math.Min(halfWidth, localX));
            float outsideZ = localZ - Math.Max(-halfDepth, Math.Min(halfDepth, localZ));

            return outsideX * outsideX + outsideZ * outsideZ <= Radius * Radius;
        }

        float reachX = halfWidth * Math.Abs(cos) + halfDepth * Math.Abs(sin);
        float reachZ = halfWidth * Math.Abs(sin) + halfDepth * Math.Abs(cos);

        return boxX - reachX <= Center.X + Radius && boxX + reachX >= Center.X - Radius &&
            boxZ - reachZ <= Center.Y + Radius && boxZ + reachZ >= Center.Y - Radius;
    }
}
