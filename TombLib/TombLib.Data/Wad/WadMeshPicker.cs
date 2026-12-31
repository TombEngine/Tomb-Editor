#nullable enable

using System;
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

        public void PickFace(int index, Ray ray, ref MeshPickHit hit)
        {
            var positions = mesh.VertexPositions;
            var face = mesh.Polys[index];

            if (!face.HasValidIndices(positions.Count))
                return;

            var second = positions[face.Index1];
            var end = positions[face.IsTriangle ? face.Index2 : face.Index3];
            TestTriangle(face, index, false, positions[face.Index0], second, end, ray, ref hit);

            if (!face.IsTriangle)
                TestTriangle(face, index, true, end, second, positions[face.Index2], ray, ref hit);
        }

        private static void TestTriangle(in WadPolygon face, int index, bool second, Vector3 a, Vector3 b, Vector3 c,
            Ray ray, ref MeshPickHit hit)
        {
            bool bothSides = hit.IncludeBackfaces || face.Texture.DoubleSided;

            if (hit.ReverseWinding)
                (b, c) = (c, b);

            if (!Collision.RayIntersectsTriangle(ray, a, b, c, bothSides, out float distance, out var weights) || distance > hit.Distance)
                return;

            if (hit.HideTransparentFaces)
            {
                // Texture coordinates still follow the original corner order after reflection.
                if (hit.ReverseWinding)
                    (weights.Y, weights.Z) = (weights.Z, weights.Y);

                if (!PassesAlphaTest(face, second, weights, hit.BilinearFilter, hit.TextureInset))
                    return;
            }

            hit.Consider(index, distance, Vector3.Cross(b - a, c - a));
        }
    }

    /// <summary>Samples the WAD texture at the hit point using the same triangle split and margin as the draw pass.</summary>
    public static bool PassesAlphaTest(in WadPolygon face, bool second, Vector3 weights, bool bilinear, float inset)
    {
        if (face.Texture.Texture is not { IsAvailable: true, Image.Width: > 0, Image.Height: > 0 } texture)
            return true;

        Span<Vector2> coords = stackalloc Vector2[4];
        var corners = face.CopyTextureCoordinates(coords);
        MathC.InsetTextureCoordinates(corners, inset);
        var first = second ? corners[3] : corners[0];
        var last = face.IsTriangle || second ? corners[2] : corners[3];
        var uv = first * weights.X + corners[1] * weights.Y + last * weights.Z;
        return texture.Image.SampleAlpha(uv, bilinear) > 0.01f * 255.0f;
    }

    private readonly record struct Entry(BoundingBox Bounds, MeshPickIndex<Geometry>? Index);
    private readonly Dictionary<WadMesh, Entry> _meshes = new(ReferenceEqualityComparer.Instance);

    /// <summary>Discard bounds and face indices after editing geometry or replacing the loaded WAD.</summary>
    public void Clear() => _meshes.Clear();

    /// <summary>Tests a normalized world ray and keeps the nearest distance in world units.</summary>
    public bool TryPick(WadMesh mesh, Matrix4x4 transform, Ray ray, ref float nearest,
        bool hideTransparentFaces = false, bool bilinearFilter = false, float textureInset = 0.5f, bool cullBackfaces = false)
        => TryPick(mesh, transform, ray, ref nearest, out _, hideTransparentFaces, bilinearFilter, textureInset, cullBackfaces);

    /// <summary>Tests a normalized world ray as the other method does, and tells which way the triangle faces.</summary>
    public bool TryPick(WadMesh mesh, Matrix4x4 transform, Ray ray, ref float nearest, out Vector3 normal,
        bool hideTransparentFaces = false, bool bilinearFilter = false, float textureInset = 0.5f, bool cullBackfaces = false)
    {
        normal = default;

        if (mesh.Polys.Count == 0 || !ray.TryToLocal(transform, out var local, out float scale))
            return false;

        var hit = new MeshPickHit(nearest * scale, includeBackfaces: !cullBackfaces)
        {
            ReverseWinding = cullBackfaces && transform.GetDeterminant() < 0.0f,
            HideTransparentFaces = hideTransparentFaces,
            BilinearFilter = bilinearFilter,
            TextureInset = textureInset
        };
        Pick(mesh, local, ref hit);

        if (hit.Face < 0)
            return false;

        nearest = hit.Distance / scale;
        normal = hit.GetNormal(transform, ray);
        return true;
    }

    /// <summary>Returns the nearest visible face using cached bounds for repeated local rays.</summary>
    public int PickCachedFace(WadMesh mesh, Ray ray)
    {
        var hit = new MeshPickHit(float.PositiveInfinity, includeBackfaces: false);
        Pick(mesh, ray, ref hit);
        return hit.Face;
    }

    private void Pick(WadMesh mesh, Ray local, ref MeshPickHit hit)
    {
        if (!_meshes.TryGetValue(mesh, out var cached))
        {
            cached = new Entry(mesh.CalculateBoundingBox(), null);
            _meshes.Add(mesh, cached);
        }

        if (cached.Index is null)
        {
            if (!Collision.RayIntersectsBox(local, cached.Bounds, out float entry) || entry >= hit.Distance)
                return;

            var index = MeshPickIndex<Geometry>.Create(new Geometry(mesh), mesh.Polys.Count, cached.Bounds);

            if (index is not null)
            {
                cached = new Entry(cached.Bounds, index);
                _meshes[mesh] = cached;
            }
        }

        if (cached.Index is { } spatialIndex)
            spatialIndex.Pick(local, ref hit);
        else
            FindFace(mesh, local, ref hit);
    }

    /// <summary>Returns the nearest visible polygon for a local ray on changing geometry, or -1 on a miss.</summary>
    public static int PickFace(WadMesh mesh, Ray ray)
    {
        var hit = new MeshPickHit(float.PositiveInfinity, includeBackfaces: false);
        FindFace(mesh, ray, ref hit);
        return hit.Face;
    }

    private static void FindFace(WadMesh mesh, Ray ray, ref MeshPickHit hit)
    {
        var geometry = new Geometry(mesh);

        for (int i = 0; i < mesh.Polys.Count; i++)
            geometry.PickFace(i, ray, ref hit);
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
