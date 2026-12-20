#nullable enable

using System;
using System.Collections.Generic;
using System.Numerics;

namespace TombLib.Rendering;

/// <summary>Reusable unit-radius geometry for editor guides and vertex markers.</summary>
public sealed class UnitSphere
{
    private readonly Vector3[] _edges;
    private readonly Vector3[] _triangles;

    public static UnitSphere VertexMarker { get; } = new(4);
    public static UnitSphere Range { get; } = new(6);
    public static UnitSphere LightMarker { get; } = new(8);
    public static UnitSphere MeshBounds { get; } = new(10);

    public ReadOnlySpan<Vector3> Edges => _edges;
    public ReadOnlySpan<Vector3> Triangles => _triangles;

    private UnitSphere(int bands)
    {
        int segments = bands * 2;
        var edges = new List<Vector3>();
        var triangles = new List<Vector3>();

        for (int band = 0; band < bands; band++)
        {
            for (int segment = 0; segment < segments; segment++)
            {
                var a = Point(band, segment);
                var b = Point(band, segment + 1);
                var c = Point(band + 1, segment);
                var d = Point(band + 1, segment + 1);

                // Each shared edge is drawn once to avoid accumulating alpha.
                edges.Add(a);
                edges.Add(c);

                if (band > 0)
                {
                    edges.Add(a);
                    edges.Add(b);
                    triangles.Add(b);
                    triangles.Add(c);
                    triangles.Add(a);
                }

                if (band < bands - 1)
                {
                    triangles.Add(d);
                    triangles.Add(c);
                    triangles.Add(b);

                    if (band > 0)
                    {
                        edges.Add(b);
                        edges.Add(c);
                    }
                }
            }
        }

        _edges = edges.ToArray();
        _triangles = triangles.ToArray();

        Vector3 Point(int band, int segment)
        {
            if (band == 0)
                return -Vector3.UnitY;

            if (band == bands)
                return Vector3.UnitY;

            float latitude = MathF.PI * (band / (float)bands - 0.5f);
            float longitude = MathF.Tau * (segment % segments) / segments;
            float radius = MathF.Cos(latitude);
            return new Vector3(radius * MathF.Sin(longitude), MathF.Sin(latitude), radius * MathF.Cos(longitude));
        }
    }
}
