#nullable enable

using System.Numerics;
using TombLib.Rendering.Graphics.Rhi;

namespace TombLib.Rendering.Preview;

public sealed class TrianglePrimitiveRenderer : ColoredPrimitiveBatch
{
    public TrianglePrimitiveRenderer(IRhiDevice device) : base(device, PrimitiveTopology.TriangleList) { }

    private static readonly Vector3[] s_marker = CreateMarker();

    private static Vector3[] CreateMarker()
    {
        const int Segments = 8;
        const int Rings = 4;
        var vertices = new System.Collections.Generic.List<Vector3>();

        for (int ring = 0; ring < Rings; ring++)
        {
            for (int segment = 0; segment < Segments; segment++)
            {
                var a = Point(ring, segment);
                var b = Point(ring, segment + 1);
                var c = Point(ring + 1, segment);
                var d = Point(ring + 1, segment + 1);

                if (ring > 0)
                    vertices.AddRange([a, b, c]);

                if (ring < Rings - 1)
                    vertices.AddRange([b, d, c]);
            }
        }

        return vertices.ToArray();

        static Vector3 Point(int ring, int segment)
        {
            float latitude = ring * System.MathF.PI / Rings;
            float longitude = segment * System.MathF.Tau / Segments;
            float radius = System.MathF.Sin(latitude);
            return new Vector3(radius * System.MathF.Cos(longitude), System.MathF.Cos(latitude), radius * System.MathF.Sin(longitude));
        }
    }

    public void AddMarker(Vector3 center, float radius, uint color)
    {
        foreach (var vertex in s_marker)
            Append(center + vertex * radius, color);
    }

    public void AddTriangle(Vector3 a, Vector3 b, Vector3 c, uint colorA, uint colorB, uint colorC)
    {
        Append(a, colorA);
        Append(b, colorB);
        Append(c, colorC);
    }
}
