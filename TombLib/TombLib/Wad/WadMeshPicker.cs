#nullable enable

using System.Collections.Generic;
using System.Numerics;
using TombLib.Utils;

namespace TombLib.Wad;

/// <summary>Tests rays against CPU mesh data, caching local bounds across changes of pose.</summary>
public sealed class WadMeshPicker
{
    private readonly struct Geometry(WadMesh mesh) : IPickGeometry
    {
        public BoundingBox GetFaceBounds(int face)
        {
            var polygon = mesh.Polys[face];
            var positions = mesh.VertexPositions;

            if (!polygon.HasValidIndices(positions.Count))
                return default;

            var a = positions[polygon.Index0];
            var b = positions[polygon.Index1];
            var c = positions[polygon.Index2];
            var min = Vector3.Min(a, Vector3.Min(b, c));
            var max = Vector3.Max(a, Vector3.Max(b, c));

            if (!polygon.IsTriangle)
            {
                var d = positions[polygon.Index3];
                min = Vector3.Min(min, d);
                max = Vector3.Max(max, d);
            }

            return new BoundingBox(min, max);
        }

        public void PickFace(int face, Ray ray, ref float nearest)
            => TestFace(mesh, face, ray, true, ref nearest);
    }

    private readonly record struct Entry(BoundingBox Bounds, MeshPickIndex<Geometry>? Index);
    private readonly Dictionary<WadMesh, Entry> _meshes = new(ReferenceEqualityComparer.Instance);

    /// <summary>Discard bounds and face indices after editing geometry or replacing the loaded WAD.</summary>
    public void Clear() => _meshes.Clear();

    /// <summary>Tests a normalized world ray and keeps the nearest distance in world units.</summary>
    public bool TryPick(WadMesh mesh, Matrix4x4 transform, Ray ray, ref float nearest)
    {
        if (mesh.Polys.Count == 0 || !ray.TryToLocal(transform, out var local, out float scale))
            return false;

        if (!_meshes.TryGetValue(mesh, out var cached))
        {
            cached = new Entry(mesh.CalculateBoundingBox(), null);
            _meshes.Add(mesh, cached);
        }

        float limit = nearest * scale;

        if (cached.Index is null)
        {
            if (!Collision.RayIntersectsBox(local, cached.Bounds, out float entry) || entry >= limit)
                return false;

            var index = MeshPickIndex<Geometry>.Create(new Geometry(mesh), mesh.Polys.Count, cached.Bounds);

            if (index is not null)
            {
                cached = new Entry(cached.Bounds, index);
                _meshes[mesh] = cached;
            }
        }

        if (cached.Index is { } spatialIndex)
        {
            float previous = limit;
            spatialIndex.Pick(local, ref limit);

            if (limit >= previous)
                return false;
        }
        else if (FindFace(mesh, local, true, ref limit) < 0)
        {
            return false;
        }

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
        int candidate = -1;

        for (int i = 0; i < mesh.Polys.Count; i++)
        {
            if (TestFace(mesh, i, ray, includeBackfaces, ref nearest))
                candidate = i;
        }

        return candidate;
    }

    private static bool TestFace(WadMesh mesh, int index, Ray ray, bool includeBackfaces, ref float nearest)
    {
        var positions = mesh.VertexPositions;
        var face = mesh.Polys[index];

        if (!face.HasValidIndices(positions.Count))
            return false;

        var second = positions[face.Index1];
        var end = positions[face.IsTriangle ? face.Index2 : face.Index3];
        bool bothSides = includeBackfaces || face.Texture.DoubleSided;
        float previous = nearest;

        if (Collision.RayIntersectsTriangle(ray, positions[face.Index0], second, end, bothSides, out float distance) && distance < nearest)
            nearest = distance;

        if (!face.IsTriangle && Collision.RayIntersectsTriangle(ray, end, second, positions[face.Index2], bothSides, out distance) && distance < nearest)
            nearest = distance;

        return nearest < previous;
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
