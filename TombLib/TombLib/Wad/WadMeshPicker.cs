#nullable enable

using System.Collections.Generic;
using System.Numerics;
using TombLib.Utils;

namespace TombLib.Wad;

/// <summary>Tests rays against CPU mesh data, caching local bounds across changes of pose.</summary>
public sealed class WadMeshPicker
{
    private readonly Dictionary<WadMesh, BoundingBox> _bounds = new(ReferenceEqualityComparer.Instance);

    /// <summary>Discard bounds after editing vertices or replacing the loaded WAD.</summary>
    public void Clear() => _bounds.Clear();

    /// <summary>Tests a normalized world ray and keeps the nearest distance in world units.</summary>
    public bool TryPick(WadMesh mesh, Matrix4x4 transform, Ray ray, ref float nearest)
    {
        if (mesh.Polys.Count == 0 || !ray.TryToLocal(transform, out var local, out float scale))
            return false;

        if (!_bounds.TryGetValue(mesh, out var bounds))
        {
            bounds = mesh.CalculateBoundingBox();
            _bounds.Add(mesh, bounds);
        }

        float limit = nearest * scale;

        if (!Collision.RayIntersectsBox(local, bounds, out float entry) || entry >= limit)
            return false;

        if (FindFace(mesh, local, true, ref limit) < 0)
            return false;

        nearest = limit / scale;
        return true;
    }

    /// <summary>Returns the nearest visible polygon for a local ray, or -1 on a miss.</summary>
    public static int PickFace(WadMesh mesh, Ray ray)
    {
        float nearest = float.PositiveInfinity;
        return FindFace(mesh, ray, false, ref nearest);
    }

    private static int FindFace(WadMesh mesh, Ray ray, bool includeBackfaces, ref float nearest)
    {
        var positions = mesh.VertexPositions;
        int candidate = -1;

        for (int i = 0; i < mesh.Polys.Count; i++)
        {
            var face = mesh.Polys[i];
            if (!face.HasValidIndices(positions.Count))
                continue;

            var second = positions[face.Index1];
            var end = positions[face.IsTriangle ? face.Index2 : face.Index3];
            bool bothSides = includeBackfaces || face.Texture.DoubleSided;

            if (Collision.RayIntersectsTriangle(ray, positions[face.Index0], second, end, bothSides, out float distance) && distance < nearest)
            {
                nearest = distance;
                candidate = i;
            }

            if (!face.IsTriangle && Collision.RayIntersectsTriangle(ray, end, second, positions[face.Index2], bothSides, out distance) && distance < nearest)
            {
                nearest = distance;
                candidate = i;
            }
        }

        return candidate;
    }

    /// <summary>Finds the nearest vertex marker and cycles only among vertices at that position on repeated clicks.</summary>
    public static int PickVertex(WadMesh mesh, Ray ray, float radius, int previous = -1)
    {
        var positions = mesh.VertexPositions;
        float nearest = float.PositiveInfinity;
        int candidate = -1;

        for (int i = 0; i < positions.Count; i++)
        {
            var sphere = new BoundingSphere(positions[i], radius);

            if (Collision.RayIntersectsSphere(ray, sphere, out float distance) && distance < nearest)
            {
                candidate = i;
                nearest = distance;
            }
        }

        if (candidate < 0 || (uint)previous >= positions.Count || positions[previous] != positions[candidate])
            return candidate;

        for (int i = previous + 1; i < positions.Count; i++)
        {
            if (positions[i] == positions[candidate])
                return i;
        }

        return candidate;
    }
}
