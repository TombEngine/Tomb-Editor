#nullable enable

using System;
using System.Collections.Generic;
using System.Numerics;

namespace TombLib.Rendering;

/// <summary>Shared unit-radius geometry for light ranges and spherical trigger volumes.</summary>
public static class UnitSphere
{
    private const int Bands = 6;
    private const int Segments = Bands * 2;
    private static readonly Vector3[] s_edges;
    private static readonly Vector3[] s_triangles;

    public static ReadOnlySpan<Vector3> Edges => s_edges;
    public static ReadOnlySpan<Vector3> Triangles => s_triangles;

    static UnitSphere()
    {
        var edges = new List<Vector3>();
        var triangles = new List<Vector3>();

        for (int band = 0; band < Bands; band++)
        {
            for (int segment = 0; segment < Segments; segment++)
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

                if (band < Bands - 1)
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

        s_edges = edges.ToArray();
        s_triangles = triangles.ToArray();
    }

    private static Vector3 Point(int band, int segment)
    {
        if (band == 0)
            return -Vector3.UnitY;

        if (band == Bands)
            return Vector3.UnitY;

        float latitude = MathF.PI * (band / (float)Bands - 0.5f);
        float longitude = MathF.Tau * (segment % Segments) / Segments;
        float radius = MathF.Cos(latitude);
        return new Vector3(radius * MathF.Sin(longitude), MathF.Sin(latitude), radius * MathF.Cos(longitude));
    }
}
