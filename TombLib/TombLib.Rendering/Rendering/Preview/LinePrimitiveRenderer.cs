#nullable enable

using System.Numerics;
using TombLib.Rendering.Graphics.Rhi;

namespace TombLib.Rendering.Preview;

public sealed class LinePrimitiveRenderer : ColoredPrimitiveBatch
{
    public LinePrimitiveRenderer(IRhiDevice device) : base(device, PrimitiveTopology.LineList) { }

    public void AddLine(Vector3 a, Vector3 b, uint colorA, uint colorB)
    {
        Append(a, colorA);
        Append(b, colorB);
    }
    /// <summary>Emit a 3D axis-aligned bounding box (12 segments).</summary>
    public void AddBox(BoundingBox box, Matrix4x4 transform, uint color)
    {
        Vector3 min = box.Minimum, max = box.Maximum;
        Vector3 c000 = Vector3.Transform(new Vector3(min.X, min.Y, min.Z), transform);
        Vector3 c100 = Vector3.Transform(new Vector3(max.X, min.Y, min.Z), transform);
        Vector3 c010 = Vector3.Transform(new Vector3(min.X, max.Y, min.Z), transform);
        Vector3 c110 = Vector3.Transform(new Vector3(max.X, max.Y, min.Z), transform);
        Vector3 c001 = Vector3.Transform(new Vector3(min.X, min.Y, max.Z), transform);
        Vector3 c101 = Vector3.Transform(new Vector3(max.X, min.Y, max.Z), transform);
        Vector3 c011 = Vector3.Transform(new Vector3(min.X, max.Y, max.Z), transform);
        Vector3 c111 = Vector3.Transform(new Vector3(max.X, max.Y, max.Z), transform);

        // Bottom rect.
        AddLine(c000, c100, color, color);
        AddLine(c100, c101, color, color);
        AddLine(c101, c001, color, color);
        AddLine(c001, c000, color, color);
        // Top rect.
        AddLine(c010, c110, color, color);
        AddLine(c110, c111, color, color);
        AddLine(c111, c011, color, color);
        AddLine(c011, c010, color, color);
        // Pillars.
        AddLine(c000, c010, color, color);
        AddLine(c100, c110, color, color);
        AddLine(c001, c011, color, color);
        AddLine(c101, c111, color, color);
    }

    /// <summary>Draws each edge of the tessellated sphere once, including the diagonals between rings.</summary>
    public void AddWireSphere(Vector3 center, float radius, UnitSphere sphere, uint color)
    {
        if (radius <= 0.0f)
            return;

        foreach (var vertex in sphere.Edges)
            Append(center + vertex * radius, color);
    }

    /// <summary>Draws a sector grid with quarter-sector subdivisions and extended axes.</summary>
    public void AddGrid(Vector3 offset, int halfSectors)
    {
        const float AxisLength = 32768.0f;
        const uint AxisColor = 0xFFFF0000;
        int extent = halfSectors * 1024;

        for (int i = -extent; i <= extent; i += 256)
        {
            uint color = i == 0 ? AxisColor : i % 1024 == 0 ? uint.MaxValue : 0xFFBFBFBF;
            float length = i == 0 ? AxisLength : extent;
            AddLine(offset + new Vector3(i, 0.0f, -length), offset + new Vector3(i, 0.0f, length), color, color);
            AddLine(offset + new Vector3(-length, 0.0f, i), offset + new Vector3(length, 0.0f, i), color, color);
        }

        AddLine(offset - Vector3.UnitY * AxisLength, offset + Vector3.UnitY * AxisLength, AxisColor, AxisColor);
    }

}
