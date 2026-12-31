using System;
using System.Numerics;
using TombEditor.Extensions;
using TombLib.Graphics;
using TombLib.Rendering.Preview;

namespace TombEditor.Rendering;

/// <summary>
/// The flat shape of a line, or of a part of one, which looks at the viewer.
/// </summary>
/// <param name="Start">The start of the line.</param>
/// <param name="Base">The end of the line, where the head begins.</param>
/// <param name="Tip">The tip of the head.</param>
/// <param name="LineAtStart">From the middle of the line to its side, at the start.</param>
/// <param name="LineAtBase">From the middle of the line to its side, at the end.</param>
/// <param name="HeadAtBase">From the middle of the head to its side, or nothing for a line without a head.</param>
internal readonly record struct LineShape(Vector3 Start, Vector3 Base, Vector3 Tip, Vector3 LineAtStart, Vector3 LineAtBase, Vector3 HeadAtBase)
{
    // The sizes are pixels of a screen without scaling.
    private const float EdgeWidth = 0.5f;

    // The head of a line that is 2 pixels wide, which is the usual width, and what it grows by with each pixel more.
    private const float HeadLength = 14.0f;
    private const float HeadWidth = 10.0f;
    private const float UsualWidth = 2.0f;
    private const float HeadGrowth = 2.0f;

    // The head stops before the place where the line ends, which can be the icon of an object.
    private const float HeadGap = 6.0f;

    // The head takes at most this part of a line that is short.
    private const float HeadMaxPart = 0.3f;

    // A shape is nearer to the viewer than its line by this many times half its width, so that a line along a floor or a wall does not dive into it with one side.
    private const float Nearness = 2.0f;

    // What is nearer to the plane of the viewer than this is not drawn.
    private const float MinDepth = 1.0f;

    /// <summary>Makes the shapes of a line.</summary>
    /// <param name="line">The line.</param>
    /// <param name="view">What the viewer sees.</param>
    /// <param name="isEdge">Whether the shapes are those of the edge, which is a little larger on all sides.</param>
    /// <returns>The shape of the line, or two for a line that goes on behind the gizmo; <see langword="null"/> for none.</returns>
    public static (LineShape? First, LineShape? Last) Create(in DrawnLineRenderer.DrawnLine line, in DrawnLineRenderer.LineView view, bool isEdge)
    {
        (Vector3 start, Vector3 end) = (line.From, line.To);
        Vector3 across = Vector3.Cross(end - start, view.Eye - start);

        // A line that leads to the eye of the viewer is a point, and one whose length is beyond all numbers has no direction.
        if (!float.IsFinite(across.LengthSquared()) || across == Vector3.Zero)
            return (null, null);

        across = Vector3.Normalize(across);

        // An end behind the viewer has no head.
        bool hasHead = line.Style.HasArrow && view.Pixels.DepthAt(end) >= MinDepth;

        if (!ClipToView(ref start, ref end, view.Pixels))
            return (null, null);

        (float enter, float leave) = view.Gizmo?.FindPart(start, end) ?? (1.0f, 1.0f);
        Vector3 way = end - start;
        var brush = new Brush(across, line.Style.Width, view, isEdge ? EdgeWidth : 0.0f);

        // The whole line, or the parts before and after the gizmo. A line that ends at the gizmo has its head there.
        return (
            enter > 0.0f ? brush.Create(start, enter < 1.0f ? start + (way * enter) : end, hasHead && leave >= 1.0f, hasGap: enter >= 1.0f) : null,
            leave < 1.0f ? brush.Create(start + (way * leave), end, hasHead, hasGap: true) : null);
    }

    /// <summary>Adds the line without its head.</summary>
    /// <param name="shapes">Draws the triangles.</param>
    /// <param name="color">The color.</param>
    public void AddLine(TrianglePrimitiveRenderer shapes, uint color)
    {
        shapes.AddTriangle(Start - LineAtStart, Start + LineAtStart, Base + LineAtBase, color, color, color);
        shapes.AddTriangle(Start - LineAtStart, Base + LineAtBase, Base - LineAtBase, color, color, color);
    }

    /// <summary>Adds the head, if there is one.</summary>
    /// <param name="shapes">Draws the triangles.</param>
    /// <param name="color">The color.</param>
    public void AddHead(TrianglePrimitiveRenderer shapes, uint color)
    {
        if (HeadAtBase != Vector3.Zero)
            shapes.AddTriangle(Base - HeadAtBase, Base + HeadAtBase, Tip, color, color, color);
    }

    // Only the part in front of the viewer has a width.
    private static bool ClipToView(ref Vector3 start, ref Vector3 end, PixelSize pixels)
    {
        float first = pixels.DepthAt(start);
        float last = pixels.DepthAt(end);

        if (first < MinDepth && last < MinDepth)
            return false;

        if (first < MinDepth)
            start = Vector3.Lerp(start, end, (MinDepth - first) / (last - first));
        else if (last < MinDepth)
            end = Vector3.Lerp(start, end, (MinDepth - first) / (last - first));

        return true;
    }

    // Makes shapes of one width. The edge is that many pixels larger on all sides.
    private readonly record struct Brush(Vector3 Across, float Width, DrawnLineRenderer.LineView View, float Edge)
    {
        public LineShape? Create(Vector3 start, Vector3 end, bool hasHead, bool hasGap)
        {
            Vector3 along = end - start;
            float length = along.Length();

            if (length <= 0.0f)
                return null;

            along /= length;

            float pixel = View.Pixels.At(end) * View.Scale;
            float larger = MathF.Max(Width - UsualWidth, 0.0f) * HeadGrowth;
            float gap = hasHead && hasGap ? MathF.Min(HeadGap * pixel, length * HeadMaxPart) : 0.0f;
            float head = hasHead ? MathF.Min((HeadLength + larger) * pixel, length * HeadMaxPart) : 0.0f;
            Vector3 tip = end - (along * gap);
            Vector3 headBase = tip - (along * head);
            float halfHead = 0.0f;

            if (hasHead)
            {
                halfHead = (head * ((HeadWidth + larger) / (HeadLength + larger)) * 0.5f) + (Edge * 2.0f * pixel);
                tip += along * (Edge * 2.0f * pixel);
                headBase -= along * (Edge * pixel);
            }

            float halfLine = ((Width * 0.5f) + Edge) * View.Scale;
            float atStart = halfLine * View.Pixels.At(start);
            float atBase = halfLine * View.Pixels.At(headBase);
            (float startPart, float basePart) = (GetPart(start, atStart), GetPart(headBase, atBase));

            // What is moved to the eye and made smaller by the same part is at the same place in the picture.
            return new LineShape(
                Vector3.Lerp(View.Eye, start, startPart), Vector3.Lerp(View.Eye, headBase, basePart), Vector3.Lerp(View.Eye, tip, basePart),
                Across * (atStart * startPart), Across * (atBase * basePart), Across * (halfHead * basePart));
        }

        private float GetPart(Vector3 position, float half)
            => 1.0f - MathF.Min(half * Nearness / Vector3.Distance(View.Eye, position), 0.5f);
    }
}
