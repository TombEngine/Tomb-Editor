#nullable enable

using System;
using System.Drawing;
using System.Numerics;
using TombLib.Rendering.Graphics.Rhi;
using TombLib.Rendering.Preview;

namespace TombEditor.Rendering;

/// <summary>Draws a small cross over the middle of the view: white, with a dark edge, so it reads on bright and on dark ground.</summary>
internal sealed class CrosshairRenderer(IRhiDevice device) : IDisposable
{
    private const uint FillColor = 0xFF_FF_FF_FFu;
    private const uint EdgeColor = 0xB0_00_00_00u;

    private const float ArmLength = 13.0f;
    private const float ArmThickness = 1.0f;
    private const float EdgeThickness = 1.0f;

    private readonly TrianglePrimitiveRenderer _shapes = new(device);

    /// <summary>Draws the cross over everything that the frame holds so far.</summary>
    /// <param name="commands">The commands of the frame.</param>
    /// <param name="viewport">The size of the view in pixels.</param>
    /// <param name="scale">The scale of the monitor: 1 draws the cross in its plain size.</param>
    public void Render(ICommandList commands, Size viewport, float scale)
    {
        float edge = MathF.Max(1.0f, MathF.Round(EdgeThickness * scale));
        var length = new Vector2(FitTo(viewport.Width, ArmLength * scale), FitTo(viewport.Height, ArmLength * scale));
        var thickness = new Vector2(FitTo(viewport.Width, ArmThickness * scale), FitTo(viewport.Height, ArmThickness * scale));

        _shapes.Begin();
        AddCross(length + new Vector2(edge * 2.0f), thickness + new Vector2(edge * 2.0f), EdgeColor);
        AddCross(length, thickness, FillColor);

        // The shapes lie around the middle of the view and are measured in pixels.
        _shapes.Flush(commands, Matrix4x4.CreateScale(2.0f / viewport.Width, 2.0f / viewport.Height, 1.0f));
    }

    public void Dispose()
        => _shapes.Dispose();

    // A whole number of pixels that leaves the same rest on both sides of the view, so the middle is exact and the edges are sharp.
    private static float FitTo(int viewport, float pixels)
    {
        int whole = Math.Max(1, (int)MathF.Round(pixels));
        return (viewport - whole) % 2 == 0 ? whole : whole + 1;
    }

    // Three parts that do not overlap, so a color that lets the view through has the same strength everywhere.
    private void AddCross(Vector2 length, Vector2 thickness, uint color)
    {
        Vector2 half = length * 0.5f;
        Vector2 inner = thickness * 0.5f;

        AddRectangle(-half.X, -inner.Y, half.X, inner.Y, color);
        AddRectangle(-inner.X, inner.Y, inner.X, half.Y, color);
        AddRectangle(-inner.X, -half.Y, inner.X, -inner.Y, color);
    }

    private void AddRectangle(float left, float bottom, float right, float top, uint color)
    {
        var a = new Vector3(left, bottom, 0.0f);
        var b = new Vector3(right, bottom, 0.0f);
        var c = new Vector3(right, top, 0.0f);
        var d = new Vector3(left, top, 0.0f);

        _shapes.AddTriangle(a, b, c, color, color, color);
        _shapes.AddTriangle(a, c, d, color, color, color);
    }
}
