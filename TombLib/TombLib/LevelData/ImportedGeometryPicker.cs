#nullable enable

using System;
using System.Buffers;
using System.Numerics;
using TombLib.Utils;

namespace TombLib.LevelData;

/// <summary>Groups nearby imported triangles for picking without changing the material index ranges.</summary>
internal sealed class ImportedGeometryPicker
{
    private const int LeafSize = 16;
    private readonly ImportedGeometryMesh _mesh;
    private readonly int[] _offsets;
    private readonly BoundingBox[] _bounds;
    private readonly int _firstLeaf;

    public ImportedGeometryPicker(ImportedGeometryMesh mesh)
    {
        _mesh = mesh;
        int count = mesh.Indices.Count / 3;
        _offsets = new int[count];
        _firstLeaf = (int)BitOperations.RoundUpToPowerOf2((uint)((count + LeafSize - 1) / LeafSize));
        _bounds = new BoundingBox[2 * _firstLeaf];

        SortTriangles();

        // Split the sorted sequence evenly so every leaf contains triangles.
        for (int i = 0; i < _firstLeaf; i++)
        {
            int start = Boundary(i);
            int end = Boundary(i + 1);
            var min = new Vector3(float.MaxValue);
            var max = new Vector3(float.MinValue);

            for (int j = start; j < end; j++)
            {
                for (int corner = 0; corner < 3; corner++)
                {
                    var position = Position(_offsets[j] + corner);
                    min = Vector3.Min(min, position);
                    max = Vector3.Max(max, position);
                }
            }

            _bounds[_firstLeaf + i] = new BoundingBox(min, max);
        }

        for (int i = _firstLeaf - 1; i > 0; i--)
            _bounds[i] = _bounds[2 * i].Union(_bounds[2 * i + 1]);
    }

    private int Boundary(int leaf) => (int)((long)leaf * _offsets.Length / _firstLeaf);

    private Vector3 Position(int index) => _mesh.Vertices[_mesh.Indices[index]].Position;

    private void SortTriangles()
    {
        var keys = ArrayPool<uint>.Shared.Rent(_offsets.Length);

        try
        {
            var min = _mesh.BoundingBox.Minimum;
            var extent = Vector3.Max(_mesh.BoundingBox.Maximum - min, new Vector3(0.00001f));
            var scale = new Vector3(1023.0f) / extent;

            for (int i = 0; i < _offsets.Length; i++)
            {
                int offset = i * 3;
                _offsets[i] = offset;
                var center = (Position(offset) + Position(offset + 1) + Position(offset + 2)) / 3.0f;
                var cell = Vector3.Clamp((center - min) * scale, Vector3.Zero, new Vector3(1023.0f));
                keys[i] = Spread((uint)cell.X) | (Spread((uint)cell.Y) << 1) | (Spread((uint)cell.Z) << 2);
            }

            Array.Sort(keys, _offsets, 0, _offsets.Length);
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

    public void Pick(Ray ray, ref float nearest)
        => Pick(ray, ref nearest, 1);

    private void Pick(Ray ray, ref float nearest, int node)
    {
        if (!Collision.RayIntersectsBox(ray, _bounds[node], out float entry) || entry >= nearest)
            return;

        if (node < _firstLeaf)
        {
            Pick(ray, ref nearest, node * 2);
            Pick(ray, ref nearest, node * 2 + 1);
            return;
        }

        int leaf = node - _firstLeaf;
        int end = Boundary(leaf + 1);

        for (int i = Boundary(leaf); i < end; i++)
            _mesh.PickTriangle(_offsets[i], ray, ref nearest);
    }
}
