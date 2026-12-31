#nullable enable

using System.Numerics;
using TombLib.Rendering.Graphics.Rhi;

namespace TombLib.Rendering.Preview;

public sealed class TrianglePrimitiveRenderer : ColoredPrimitiveBatch
{
    public TrianglePrimitiveRenderer(IRhiDevice device) : base(device, PrimitiveTopology.TriangleList) { }

    /// <summary>Initializes a new instance of the <see cref="TrianglePrimitiveRenderer"/> class for an overlay.</summary>
    /// <param name="device">The device.</param>
    /// <param name="depth">Whether what is drawn already hides the triangles, and whether they hide what is drawn later.</param>
    public TrianglePrimitiveRenderer(IRhiDevice device, DepthStencilState depth) : base(device, PrimitiveTopology.TriangleList, depth) { }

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
