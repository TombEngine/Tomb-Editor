#nullable enable

using System;
using System.Collections.Generic;
using System.Numerics;
using TombLib.Graphics;
using TombLib.LevelData;

namespace TombLib.Rendering;

/// <summary>Converts imported triangles to atlas-local texture coordinates during mesh upload.</summary>
public static class ImportedAtlasGeometry
{
    /// <summary>Marks imported faces for their distinct alpha cutoff in Object.hlsl.</summary>
    public static uint PackLayer(int layer) => (uint)layer | 0x80000000u;

    /// <summary>Copies a whole image and wraps opposite edges into its atlas gutter, including the corners.</summary>
    public static void CopyRepeatingImage(ReadOnlySpan<uint> source, int width, int height, Span<uint> destination, int stride, int gutter)
    {
        for (int y = 0; y < height; y++)
        {
            var input = source.Slice(y * width, width);
            var row = destination.Slice((y + gutter) * stride, width + gutter * 2);
            input.CopyTo(row[gutter..]);

            for (int i = 0; i < gutter; i++)
            {
                int offset = i % width;
                row[gutter - 1 - i] = input[width - 1 - offset];
                row[gutter + width + i] = input[offset];
            }
        }

        int paddedWidth = width + gutter * 2;

        for (int i = 0; i < gutter; i++)
        {
            int offset = i % height;
            destination.Slice((gutter + height - 1 - offset) * stride, paddedWidth).CopyTo(destination[((gutter - 1 - i) * stride)..]);
            destination.Slice((gutter + offset) * stride, paddedWidth).CopyTo(destination[((gutter + height + i) * stride)..]);
        }
    }

    /// <summary>Emits triangles without changing the model used for picking and level compilation.</summary>
    public static void Emit(ImportedGeometryMesh mesh, Submesh part, Action<ImportedGeometryVertex> emit)
        => Emit(mesh.Vertices, mesh.Indices, part, emit);

    /// <summary>Emits the triangles of a part of a mesh with vertices that stand for those of the mesh, such as ones with other colors.</summary>
    public static void Emit(IReadOnlyList<ImportedGeometryVertex> vertices, IReadOnlyList<int> indices, Submesh part, Action<ImportedGeometryVertex> emit)
    {
        var image = part.Material.Texture?.Image;
        var size = new Vector2(image?.Width ?? 1, image?.Height ?? 1);
        int end = part.BaseIndex + part.NumIndices;
        Span<ImportedGeometryVertex> triangle = stackalloc ImportedGeometryVertex[3];

        for (int i = part.BaseIndex; i < end; i += 3)
        {
            var a = vertices[indices[i]];
            var b = vertices[indices[i + 1]];
            var c = vertices[indices[i + 2]];

            if (a.UV.X >= 0 && a.UV.Y >= 0 && b.UV.X >= 0 && b.UV.Y >= 0 && c.UV.X >= 0 && c.UV.Y >= 0)
            {
                emit(a);
                emit(b);
                emit(c);
                continue;
            }

            triangle[0] = a;
            triangle[1] = b;
            triangle[2] = c;
            Split(triangle, size, 0, emit);
        }
    }

    // The importer reduces each axis to [-size, size]. Clip at zero before wrapping
    // so the two sides interpolate independently instead of stretching across the page.
    private static void Split(ReadOnlySpan<ImportedGeometryVertex> polygon, Vector2 size, int axis, Action<ImportedGeometryVertex> emit)
    {
        if (axis == 2)
        {
            for (int i = 2; i < polygon.Length; i++)
            {
                emit(polygon[0]);
                emit(polygon[i - 1]);
                emit(polygon[i]);
            }

            return;
        }

        // Clipping a convex polygon by a plane adds at most one vertex.
        Span<ImportedGeometryVertex> negative = stackalloc ImportedGeometryVertex[5];
        Span<ImportedGeometryVertex> positive = stackalloc ImportedGeometryVertex[5];
        int left = 0;
        int right = 0;
        var previous = polygon[^1];
        bool hasNegative = false;

        foreach (var vertex in polygon)
        {
            float from = previous.UV[axis];
            float to = vertex.UV[axis];

            if ((from < 0 && to > 0) || (from > 0 && to < 0))
            {
                float t = from / (from - to);
                var edge = new ImportedGeometryVertex
                {
                    Position = Vector3.Lerp(previous.Position, vertex.Position, t),
                    Color = Vector3.Lerp(previous.Color, vertex.Color, t),
                    Normal = Vector3.Lerp(previous.Normal, vertex.Normal, t),
                    UV = Vector2.Lerp(previous.UV, vertex.UV, t)
                };
                edge.UV[axis] = 0.0f;
                negative[left++] = edge;
                positive[right++] = edge;
            }

            if (to <= 0)
                negative[left++] = vertex;

            if (to >= 0)
                positive[right++] = vertex;

            hasNegative |= to < 0;
            previous = vertex;
        }

        if (hasNegative && left >= 3)
        {
            foreach (ref var vertex in negative[..left])
                vertex.UV[axis] += size[axis];

            Split(negative[..left], size, axis + 1, emit);
        }

        if (right >= 3)
            Split(positive[..right], size, axis + 1, emit);
    }
}
