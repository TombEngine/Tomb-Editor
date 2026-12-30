#nullable enable

using System;
using System.Buffers;
using System.Numerics;
using TombLib.Utils;

namespace TombLib;

internal interface IPickGeometry
{
    BoundingBox GetFaceBounds(int face);
    void PickFace(int face, Ray ray, ref MeshPickHit hit);
}

internal struct MeshPickHit(float limit, bool includeBackfaces)
{
    public readonly bool IncludeBackfaces = includeBackfaces;
    public bool ReverseWinding;
    public bool AlphaTest;
    public bool HideTransparentFaces;
    public bool BilinearFilter;
    public float TextureInset;
    public float Distance = limit;
    public int Face = -1;

    /// <summary>The direction of the triangle that was hit, in any length and to either side.</summary>
    public Vector3 Normal;

    /// <summary>Gets the direction of the triangle in the world with the length 1, to the side that a ray comes from.</summary>
    /// <param name="transform">The matrix from the mesh to the world, which stretches all directions alike.</param>
    /// <param name="ray">The ray in the world.</param>
    /// <returns>The direction.</returns>
    public readonly Vector3 GetNormal(Matrix4x4 transform, Ray ray)
    {
        var normal = Vector3.Normalize(Vector3.TransformNormal(Normal, transform));

        return Vector3.Dot(normal, ray.Direction) > 0.0f ? -normal : normal;
    }

    public void Consider(int face, float distance, Vector3 normal)
    {
        // Coincident faces must resolve in source order regardless of spatial traversal order.
        if (distance < Distance || (distance == Distance && face < Face))
        {
            Distance = distance;
            Face = face;
            Normal = normal;
        }
    }
}

/// <summary>Groups nearby faces for picking without changing the order of the source geometry.</summary>
internal sealed class MeshPickIndex<T> where T : struct, IPickGeometry
{
    private const int LeafSize = 16;
    private readonly T _geometry;
    private readonly int[] _faces;
    private readonly BoundingBox[] _bounds;
    private readonly int _firstLeaf;

    public static MeshPickIndex<T>? Create(T geometry, int count, BoundingBox bounds)
        => count < 128 ? null : new MeshPickIndex<T>(geometry, count, bounds);

    private MeshPickIndex(T geometry, int count, BoundingBox bounds)
    {
        _geometry = geometry;
        _faces = new int[count];
        _firstLeaf = (int)BitOperations.RoundUpToPowerOf2((uint)((count + LeafSize - 1) / LeafSize));
        _bounds = new BoundingBox[2 * _firstLeaf];

        SortFaces(bounds);

        // Split the sorted sequence evenly so every leaf contains faces.
        for (int i = 0; i < _firstLeaf; i++)
        {
            int start = Boundary(i);
            int end = Boundary(i + 1);
            var leaf = geometry.GetFaceBounds(_faces[start]);

            for (int j = start + 1; j < end; j++)
                leaf = leaf.Union(geometry.GetFaceBounds(_faces[j]));

            _bounds[_firstLeaf + i] = leaf;
        }

        for (int i = _firstLeaf - 1; i > 0; i--)
            _bounds[i] = _bounds[2 * i].Union(_bounds[2 * i + 1]);
    }

    private int Boundary(int leaf) => (int)((long)leaf * _faces.Length / _firstLeaf);

    private void SortFaces(BoundingBox bounds)
    {
        var keys = ArrayPool<uint>.Shared.Rent(_faces.Length);

        try
        {
            var min = bounds.Minimum;
            var extent = Vector3.Max(bounds.Maximum - min, new Vector3(0.00001f));
            var scale = new Vector3(1023.0f) / extent;

            for (int i = 0; i < _faces.Length; i++)
            {
                _faces[i] = i;
                var center = _geometry.GetFaceBounds(i).Center;
                var cell = Vector3.Clamp((center - min) * scale, Vector3.Zero, new Vector3(1023.0f));
                keys[i] = Spread((uint)cell.X) | (Spread((uint)cell.Y) << 1) | (Spread((uint)cell.Z) << 2);
            }

            Array.Sort(keys, _faces, 0, _faces.Length);
        }
        finally
        {
            ArrayPool<uint>.Shared.Return(keys);
        }
    }

    // Leave two bits between consecutive coordinate bits for the other axes of the Morton code.
    private static uint Spread(uint value)
    {
        value = (value | (value << 16)) & 0x030000FF;
        value = (value | (value << 8)) & 0x0300F00F;
        value = (value | (value << 4)) & 0x030C30C3;
        return (value | (value << 2)) & 0x09249249;
    }

    public void Pick(Ray ray, ref MeshPickHit hit)
        => Pick(ray, ref hit, 1);

    private void Pick(Ray ray, ref MeshPickHit hit, int node)
    {
        if (!Collision.RayIntersectsBox(ray, _bounds[node], out float entry) || entry > hit.Distance)
            return;

        if (node < _firstLeaf)
        {
            Pick(ray, ref hit, node * 2);
            Pick(ray, ref hit, node * 2 + 1);
            return;
        }

        int leaf = node - _firstLeaf;
        int end = Boundary(leaf + 1);

        for (int i = Boundary(leaf); i < end; i++)
            _geometry.PickFace(_faces[i], ray, ref hit);
    }
}
