#nullable enable

using System;
using System.Collections.Generic;
using System.Numerics;

namespace TombLib.LevelData.Analysis.Texturing;

/// <summary>
/// How a triangle of a face lays its texture over space: the affine map from a point of the plane of the triangle to texture coordinates, which the corners and their texture
/// coordinates fix. It also reads a point that lies beyond the triangle, on the plane, to tell where the texture would run on.
/// </summary>
internal sealed class FaceMap
{
    private readonly Vector3 _origin;
    private readonly Vector3 _first;
    private readonly Vector3 _second;
    private readonly Vector2 _uvOrigin;
    private readonly Vector2 _uvFirst;
    private readonly Vector2 _uvSecond;
    private readonly double _g11;
    private readonly double _g12;
    private readonly double _g22;
    private readonly double _determinant;

    private FaceMap(Vector3 p0, Vector3 p1, Vector3 p2, Vector2 t0, Vector2 t1, Vector2 t2, double g11, double g12, double g22, double determinant)
    {
        _origin = p0;
        _first = p1 - p0;
        _second = p2 - p0;
        _uvOrigin = t0;
        _uvFirst = t1 - t0;
        _uvSecond = t2 - t0;
        _g11 = g11;
        _g12 = g12;
        _g22 = g22;
        _determinant = determinant;
    }

    /// <summary>Gets the unit normal of the plane, in the winding of the corners.</summary>
    public Vector3 Normal
        => Vector3.Normalize(Vector3.Cross(_first, _second));

    /// <summary>
    /// Makes the map of a triangle.
    /// </summary>
    /// <param name="corners">The corners of the face.</param>
    /// <param name="uvs">The texture coordinates of the corners.</param>
    /// <param name="triangle">The indexes of the three corners of the triangle.</param>
    /// <returns>The map, or <see langword="null"/> when the triangle has no area in space.</returns>
    public static FaceMap? Create(IReadOnlyList<Vector3> corners, IReadOnlyList<Vector2> uvs, int[] triangle)
    {
        Vector3 p0 = corners[triangle[0]];
        Vector3 e1 = corners[triangle[1]] - p0;
        Vector3 e2 = corners[triangle[2]] - p0;
        double g11 = Vector3.Dot(e1, e1);
        double g12 = Vector3.Dot(e1, e2);
        double g22 = Vector3.Dot(e2, e2);
        double determinant = g11 * g22 - g12 * g12;

        if (determinant <= 1e-6 * g11 * g22 || determinant <= 0.0)
            return null;

        return new FaceMap(p0, corners[triangle[1]], corners[triangle[2]], uvs[triangle[0]], uvs[triangle[1]], uvs[triangle[2]], g11, g12, g22, determinant);
    }

    /// <summary>
    /// Gets the texture coordinates at a point, taken onto the plane of the triangle.
    /// </summary>
    /// <param name="point">The point, in world units.</param>
    /// <returns>The texture coordinates, in pixels.</returns>
    public Vector2 UvAt(Vector3 point)
    {
        Vector3 offset = point - _origin;
        double r1 = Vector3.Dot(offset, _first);
        double r2 = Vector3.Dot(offset, _second);
        double alpha = (r1 * _g22 - r2 * _g12) / _determinant;
        double beta = (r2 * _g11 - r1 * _g12) / _determinant;

        return _uvOrigin + (float)alpha * _uvFirst + (float)beta * _uvSecond;
    }

    /// <summary>
    /// Gets how many texture pixels one world unit of the triangle shows, along the direction where it shows the most and the one where it shows the fewest. The two are equal when
    /// the texture keeps its proportions; their ratio is how much the texture is stretched.
    /// </summary>
    /// <returns>The larger and the smaller density, in pixels per world unit.</returns>
    public (double Larger, double Smaller) GetDensity()
    {
        // An orthonormal frame on the plane: the first edge along x, the second edge in the xy-plane.
        double length = Math.Sqrt(_g11);
        double q2x = _g12 / length;
        double q2y = Math.Sqrt(_determinant) / length;

        // The map M takes plane coordinates to texture coordinates: M * (length, 0) = uvFirst and M * (q2x, q2y) = uvSecond.
        double m00 = _uvFirst.X / length;
        double m10 = _uvFirst.Y / length;
        double m01 = (_uvSecond.X - m00 * q2x) / q2y;
        double m11 = (_uvSecond.Y - m10 * q2x) / q2y;

        double sum = m00 * m00 + m01 * m01 + m10 * m10 + m11 * m11;
        double product = m00 * m11 - m01 * m10;
        double root = Math.Sqrt(Math.Max(0.0, sum * sum - 4.0 * product * product));

        return (Math.Sqrt((sum + root) * 0.5), Math.Sqrt(Math.Max(0.0, (sum - root) * 0.5)));
    }
}
