using System;
using System.Collections.Generic;
using System.Numerics;
using TombLib;
using TombLib.LevelData;
using TombLib.Utils;

namespace TombEditor.Rendering;

/// <summary>World-space marker geometry and its analytic picking bounds.</summary>
internal static class ServiceMarker
{
    private const float Radius = 128.0f;
    private static readonly Vector3[] s_cube = CreateCube();
    private static readonly Vector3[] s_sphere = CreateSphere();

    // The circumscribed sphere covers all eight corners at any cube rotation.
    private static readonly float s_cubeRadius = Radius * MathF.Sqrt(3.0f);

    internal static BoundingSphere Bounds(Vector3 center, bool light) => new(center, light ? Radius : s_cubeRadius);

    internal static ReadOnlySpan<Vector3> Triangles(bool light) => light ? s_sphere : s_cube;

    internal static bool TryPick(Ray ray, PositionBasedObjectInstance marker, out float distance)
    {
        if (marker is LightInstance)
            return Collision.RayIntersectsSphere(ray, Bounds(marker.WorldPosition, true), out distance);

        // A rigid transform keeps the ray distance comparable to other world-space hits.
        var model = marker.RotationPositionMatrix;
        var inverseRotation = Matrix4x4.Transpose(model);
        var local = new Ray(Vector3.TransformNormal(ray.Position - model.Translation, inverseRotation),
            Vector3.TransformNormal(ray.Direction, inverseRotation));
        var offset = new Vector3(Radius);
        return Collision.RayIntersectsBox(local, new BoundingBox(-offset, offset), out distance);
    }

    private static Vector3[] CreateCube()
    {
        var vertices = new List<Vector3>(36);
        AddFaces(Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ);
        AddFaces(Vector3.UnitY, Vector3.UnitZ, Vector3.UnitX);
        AddFaces(Vector3.UnitZ, Vector3.UnitX, Vector3.UnitY);
        return vertices.ToArray();

        void AddFaces(Vector3 normal, Vector3 x, Vector3 y)
        {
            for (int side = -1; side <= 1; side += 2)
            {
                var center = normal * side;
                var a = (center - x - y) * Radius;
                var b = (center + x - y) * Radius;
                var c = (center + x + y) * Radius;
                var d = (center - x + y) * Radius;
                vertices.AddRange([a, b, c, a, c, d]);
            }
        }
    }

    private static Vector3[] CreateSphere()
    {
        // Subdivide an octahedron once at startup, keeping the six axial extrema exact.
        var vertices = new List<Vector3>(384);

        for (int x = -1; x <= 1; x += 2)
        {
            for (int y = -1; y <= 1; y += 2)
            {
                for (int z = -1; z <= 1; z += 2)
                    AddFace(Vector3.UnitX * x, Vector3.UnitY * y, Vector3.UnitZ * z, 2);
            }
        }

        return vertices.ToArray();

        void AddFace(Vector3 a, Vector3 b, Vector3 c, int depth)
        {
            if (depth == 0)
            {
                vertices.Add(a * Radius);
                vertices.Add(b * Radius);
                vertices.Add(c * Radius);
                return;
            }

            var ab = Vector3.Normalize(a + b);
            var bc = Vector3.Normalize(b + c);
            var ca = Vector3.Normalize(c + a);
            AddFace(a, ab, ca, depth - 1);
            AddFace(b, bc, ab, depth - 1);
            AddFace(c, ca, bc, depth - 1);
            AddFace(ab, bc, ca, depth - 1);
        }
    }
}
