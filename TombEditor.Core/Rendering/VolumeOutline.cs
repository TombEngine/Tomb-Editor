using System;
using System.Numerics;
using TombLib;
using TombLib.LevelData;

namespace TombEditor.Rendering;

/// <summary>
/// The outline of a volume as the 3D view shows it: the edges of a box and the rim of a sphere. It lights up under the pointer and is picked there.
/// </summary>
/// <param name="viewProjection">The matrix of the view.</param>
/// <param name="eye">The place of the viewer in the world.</param>
/// <param name="viewportSize">The size of the view in pixels.</param>
internal readonly struct VolumeOutline(in Matrix4x4 viewProjection, Vector3 eye, Vector2 viewportSize)
{
    /// <summary>The number of edges of a box.</summary>
    public const int EdgeCount = 12;

    /// <summary>The number of lines that show the rim of a sphere.</summary>
    public const int RimSegments = 64;

    // What is nearer to the plane of the viewer than this is not seen.
    private const float MinDepth = 1.0f;

    private readonly Matrix4x4 _viewProjection = viewProjection;

    /// <summary>Gets an edge of a box.</summary>
    /// <param name="box">The box.</param>
    /// <param name="transform">The place and the turn of the box in the world.</param>
    /// <param name="index">The number of the edge.</param>
    /// <returns>The ends in the world.</returns>
    public static (Vector3 From, Vector3 To) GetEdge(BoxVolumeInstance box, in Matrix4x4 transform, int index)
    {
        int axis = index / 4;
        Vector3 from = box.Size * 0.5f;
        from[(axis + 1) % 3] *= (index & 1) == 0 ? 1.0f : -1.0f;
        from[(axis + 2) % 3] *= (index & 2) == 0 ? 1.0f : -1.0f;

        Vector3 to = from;
        to[axis] = -to[axis];

        return (Vector3.Transform(from, transform), Vector3.Transform(to, transform));
    }

    /// <summary>Gets the circle that a viewer sees as the rim of a sphere.</summary>
    /// <param name="sphere">The sphere.</param>
    /// <param name="eye">The place of the viewer in the world.</param>
    /// <param name="rim">The circle.</param>
    /// <returns><see langword="false"/> from inside of the sphere, which has no rim there.</returns>
    public static bool TryGetRim(SphereVolumeInstance sphere, Vector3 eye, out Rim rim)
    {
        Vector3 center = sphere.WorldPosition;
        Vector3 toEye = eye - center;
        float radius = sphere.Size * 0.5f;
        float distance = toEye.Length();

        if (distance <= radius * 1.001f)
        {
            rim = default;
            return false;
        }

        float share = radius / distance;
        Vector3 axis = toEye / distance;

        rim = new Rim(center + (axis * radius * share), axis, radius * MathF.Sqrt(1.0f - (share * share)));
        return true;
    }

    /// <summary>Finds the places of an outline that are within some pixels of the pointer.</summary>
    /// <param name="volume">The volume.</param>
    /// <param name="ray">The ray of the pointer.</param>
    /// <param name="pointer">The pointer in the view, in pixels.</param>
    /// <param name="tolerance">How far the pointer can be from a line, in pixels.</param>
    /// <param name="places">Takes the places in the world, at most one for each edge.</param>
    /// <returns>The number of places.</returns>
    public int FindPlaces(VolumeInstance volume, Ray ray, Vector2 pointer, float tolerance, Span<Vector3> places)
    {
        int count = 0;

        if (volume is BoxVolumeInstance box)
        {
            Matrix4x4 transform = box.RotationPositionMatrix;

            for (int i = 0; i < EdgeCount; i++)
            {
                (Vector3 from, Vector3 to) = GetEdge(box, transform, i);

                if (IsNear(from, to, pointer, tolerance, out Vector3 place))
                    places[count++] = place;
            }
        }
        else if (volume is SphereVolumeInstance sphere && TryGetRim(sphere, eye, out Rim rim))
        {
            Vector3 place = rim.GetNearest(ray.Direction);

            if (TryProject(place, out Vector2 pixel) && Vector2.DistanceSquared(pixel, pointer) <= tolerance * tolerance)
                places[count++] = place;
        }

        return count;
    }

    private static Vector2 GetPixel(Vector4 clip, Vector2 viewport)
        => new(((clip.X / clip.W) + 1.0f) * viewport.X * 0.5f, (1.0f - (clip.Y / clip.W)) * viewport.Y * 0.5f);

    private bool TryProject(Vector3 position, out Vector2 pixel)
    {
        Vector4 clip = Vector4.Transform(position, _viewProjection);
        pixel = clip.W >= MinDepth ? GetPixel(clip, viewportSize) : default;

        return clip.W >= MinDepth;
    }

    private bool IsNear(Vector3 from, Vector3 to, Vector2 pointer, float tolerance, out Vector3 place)
    {
        place = default;
        Vector4 start = Vector4.Transform(from, _viewProjection);
        Vector4 end = Vector4.Transform(to, _viewProjection);

        if (start.W < MinDepth && end.W < MinDepth)
            return false;

        // Only the part in front of the viewer has a place on the screen.
        float first = 0.0f;
        float last = 1.0f;

        if (start.W < MinDepth)
            first = (MinDepth - start.W) / (end.W - start.W);
        else if (end.W < MinDepth)
            last = (MinDepth - start.W) / (end.W - start.W);

        Vector4 a = Vector4.Lerp(start, end, first);
        Vector4 b = Vector4.Lerp(start, end, last);
        Vector2 pixel = GetPixel(a, viewportSize);
        Vector2 way = GetPixel(b, viewportSize) - pixel;
        float length = way.LengthSquared();
        float share = length > 0.0f ? Math.Clamp(Vector2.Dot(pointer - pixel, way) / length, 0.0f, 1.0f) : 0.0f;

        if (Vector2.DistanceSquared(pixel + (way * share), pointer) > tolerance * tolerance)
            return false;

        // Half of the way on the screen is not half of the way in the world.
        float weight = share * a.W;
        float part = weight / (((1.0f - share) * b.W) + weight);

        place = Vector3.Lerp(from, to, first + ((last - first) * part));
        return true;
    }

    /// <summary>The circle that is seen as the rim of a sphere.</summary>
    /// <param name="Center">The middle of the circle.</param>
    /// <param name="Axis">The direction to the viewer.</param>
    /// <param name="Radius">The radius.</param>
    public readonly record struct Rim(Vector3 Center, Vector3 Axis, float Radius)
    {
        /// <summary>Gets a point of the circle.</summary>
        /// <param name="index">The number of the point, up to <see cref="RimSegments"/>.</param>
        /// <returns>The point in the world.</returns>
        public Vector3 GetPoint(int index)
        {
            Vector3 right = Vector3.Normalize(Vector3.Cross(Math.Abs(Axis.Y) > 0.9f ? Vector3.UnitX : Vector3.UnitY, Axis));
            (float sin, float cos) = MathF.SinCos(index % RimSegments * MathF.Tau / RimSegments);

            return Center + (((right * cos) + (Vector3.Cross(Axis, right) * sin)) * Radius);
        }

        /// <summary>Gets the point of the circle that is nearest to where a ray from the viewer goes.</summary>
        /// <param name="direction">The direction of the ray.</param>
        /// <returns>The point in the world.</returns>
        public Vector3 GetNearest(Vector3 direction)
        {
            Vector3 across = direction - (Axis * Vector3.Dot(direction, Axis));
            float length = across.Length();

            return length > 0.0f ? Center + (across * (Radius / length)) : GetPoint(0);
        }
    }
}
