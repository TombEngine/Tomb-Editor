#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace TombLib.Wad.Openings;

/// <summary>A hinge: the line that a leaf turns about, as long as the leaf, and the edge of the leaf at it.</summary>
/// <param name="Start">The first end of the line.</param>
/// <param name="End">The last end of the line.</param>
/// <param name="Edge">The edge of the leaf.</param>
internal readonly record struct HingeLine(Vector3 Start, Vector3 End, HingeEdge Edge);

/// <summary>Finds the edge of a leaf that lies along the line that it turns about.</summary>
internal static class HingeEdgeFinder
{
    // The part of the leaf beside the hinge that tells its thickness there, so a door handle does not make the hinge thick.
    private const float PartAtHinge = 0.25f;

    // The leaf lies along an axis of the object unless another direction makes it thinner than this part.
    private const float ThinnerPart = 0.9f;

    /// <summary>Finds the edge.</summary>
    /// <param name="points">The points of the leaf.</param>
    /// <param name="onLine">A point on the line.</param>
    /// <param name="axis">The direction of the line, with a length of 1.</param>
    /// <param name="stray">How far the line may be from the edge.</param>
    /// <returns>The edge, or <see langword="null"/> when the line is not at an edge of the leaf.</returns>
    public static HingeLine? Find(IReadOnlyList<Vector3> points, Vector3 onLine, Vector3 axis, float stray)
    {
        var inward = GetWidthDirection(points, axis);
        var (low, high) = Measure(points, onLine, inward);

        if (-low > high)
        {
            inward = -inward;
            (low, high) = (-high, -low);
        }

        if (MathF.Abs(low) > stray || high - low <= 0.0f)
            return null;

        var outward = Vector3.Cross(axis, inward);
        float limit = low + ((high - low) * PartAtHinge);
        Vector3[] atHinge = [.. points.Where(point => Vector3.Dot(point - onLine, inward) <= limit)];
        var (bottom, top) = Measure(atHinge, onLine, axis);
        var (back, front) = Measure(atHinge, onLine, outward);
        var edge = onLine + (inward * low) + (outward * ((back + front) * 0.5f));

        return new HingeLine(onLine + (axis * bottom), onLine + (axis * top), new HingeEdge(edge + (axis * bottom), edge + (axis * top), inward, (front - back) * 0.5f));
    }

    // Seen along the hinge a leaf is a thin strip. Its width goes along the direction at right angles to the one in which it is the thinnest.
    private static Vector3 GetWidthDirection(IReadOnlyList<Vector3> points, Vector3 axis)
    {
        var first = GetSideAxis(axis);
        var best = first;
        float thinnest = float.MaxValue;

        for (int degrees = 0; degrees < 180; degrees++)
        {
            // The two axes of the object come first, and any other direction has to be clearly better.
            foreach (int angle in degrees == 0 ? (ReadOnlySpan<int>)[0, 90] : degrees == 90 ? [] : [degrees])
            {
                var direction = Vector3.Transform(first, Quaternion.CreateFromAxisAngle(axis, MathC.DegToRad(angle)));
                var (low, high) = Measure(points, Vector3.Zero, Vector3.Cross(axis, direction));
                float thickness = high - low;

                if (thickness < (angle is 0 or 90 ? thinnest : thinnest * ThinnerPart))
                {
                    thinnest = thickness;
                    best = direction;
                }
            }
        }

        return best;
    }

    // The axis of the object that is the most at right angles to the hinge, made fully so.
    private static Vector3 GetSideAxis(Vector3 axis)
    {
        var side = MathF.Abs(axis.X) <= MathF.Abs(axis.Y) && MathF.Abs(axis.X) <= MathF.Abs(axis.Z) ? Vector3.UnitX : MathF.Abs(axis.Y) <= MathF.Abs(axis.Z) ? Vector3.UnitY : Vector3.UnitZ;
        return Vector3.Normalize(side - (axis * Vector3.Dot(side, axis)));
    }

    private static (float Low, float High) Measure(IReadOnlyList<Vector3> points, Vector3 from, Vector3 direction)
    {
        float low = float.MaxValue;
        float high = float.MinValue;

        foreach (var point in points)
        {
            float distance = Vector3.Dot(point - from, direction);
            low = MathF.Min(low, distance);
            high = MathF.Max(high, distance);
        }

        return (low, high);
    }
}
