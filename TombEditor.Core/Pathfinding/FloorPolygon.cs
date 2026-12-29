using System.Collections.Generic;
using System.Numerics;

namespace TombEditor.Pathfinding;

/// <summary>
/// A flat piece of floor with corners in order, that straight lines cut as they are seen from above. Each piece stays in the plane of the floor, whatever its slope.
/// </summary>
/// <param name="corners">The corners. The piece has no hollow side.</param>
internal sealed class FloorPolygon(IReadOnlyList<Vector3> corners)
{
    /// <summary>Gets a value indicating whether nothing is left of the piece.</summary>
    public bool IsEmpty => corners.Count < 3;

    /// <summary>Cuts the piece in two along the line where <paramref name="x"/> * X + <paramref name="z"/> * Z is <paramref name="limit"/>.</summary>
    /// <param name="x">The factor of X.</param>
    /// <param name="z">The factor of Z.</param>
    /// <param name="limit">The value on the line.</param>
    /// <returns>The part below the limit and the part above it; either can be empty.</returns>
    public (FloorPolygon Below, FloorPolygon Above) Cut(float x, float z, float limit)
    {
        var below = new List<Vector3>();
        var above = new List<Vector3>();

        for (int i = 0; i < corners.Count; i++)
        {
            Vector3 corner = corners[i];
            Vector3 next = corners[(i + 1) % corners.Count];
            float side = corner.X * x + corner.Z * z - limit;
            float nextSide = next.X * x + next.Z * z - limit;

            if (side <= 0.0f)
                below.Add(corner);

            if (side >= 0.0f)
                above.Add(corner);

            if (side * nextSide < 0.0f)
            {
                var crossing = Vector3.Lerp(corner, next, side / (side - nextSide));
                below.Add(crossing);
                above.Add(crossing);
            }
        }

        return (new FloorPolygon(below), new FloorPolygon(above));
    }

    /// <summary>Adds the piece as triangles.</summary>
    /// <param name="triangles">Gets three corners for each triangle.</param>
    /// <param name="offset">What is added to each corner.</param>
    public void AddTo(List<Vector3> triangles, Vector3 offset)
    {
        for (int i = 2; i < corners.Count; i++)
        {
            triangles.Add(corners[0] + offset);
            triangles.Add(corners[i - 1] + offset);
            triangles.Add(corners[i] + offset);
        }
    }
}
