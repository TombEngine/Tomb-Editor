#nullable enable

using System.Numerics;
using TombLib.Rendering.Graphics.Rhi;

namespace TombLib.Rendering.Preview;

public sealed class TrianglePrimitiveRenderer : ColoredPrimitiveBatch
{
    public TrianglePrimitiveRenderer(IRhiDevice device) : base(device, PrimitiveTopology.TriangleList) { }

    public void AddMarker(Vector3 center, float radius, uint color)
    {
        foreach (var vertex in UnitSphere.VertexMarker.Triangles)
            Append(center + vertex * radius, color);
    }

    public void AddTriangle(Vector3 a, Vector3 b, Vector3 c, uint colorA, uint colorB, uint colorC)
    {
        Append(a, colorA);
        Append(b, colorB);
        Append(c, colorC);
    }
}
