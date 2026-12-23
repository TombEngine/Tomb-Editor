#nullable enable

using System;
using SkiaSharp;

namespace TombLib.Rendering.Graphics.Text;

/// <summary>
/// Scales the outline of a glyph so that its baseline, the height of the small letters, the height of the capitals and its own top each fall on a pixel row.
/// A top or a bottom between two rows would leave a faint row along every horizontal edge. The parts between these heights stretch evenly. A flat glyph, such as an
/// underscore, fills whole rows, at least one: across two rows it would nearly vanish.
/// </summary>
internal readonly ref struct PixelRows
{
    // How far, for each unit of the em, a round letter such as an o sticks out over the flat ones.
    private const float Overshoot = 0.03f;

    // How high, for each unit of the em, a glyph is at most to count as flat.
    private const float FlatHeight = 0.15f;

    private readonly float _scale;
    private readonly bool _isFlatAtBaseline;

    // The heights over the baseline in font units, from the bottom up, and the pixel rows that they fall on.
    private readonly float[] _heights;
    private readonly float[] _rows;

    /// <summary>Finds the rows for a glyph. The heights are font units over the baseline.</summary>
    public PixelRows(float top, float bottom, float xHeight, float capHeight, int unitsPerEm, int pixelsPerEm)
    {
        _scale = (float)pixelsPerEm / unitsPerEm;

        if (top - bottom <= FlatHeight * unitsPerEm)
        {
            float row = MathF.Round(bottom * _scale);

            _heights = [bottom, top];
            _rows = [row, row + MathF.Max(1.0f, MathF.Round((top - bottom) * _scale))];
            return;
        }

        ReadOnlySpan<float> candidates = [xHeight, capHeight, top];
        Span<float> heights = stackalloc float[4];
        Span<float> rows = stackalloc float[4];
        float overshoot = Overshoot * unitsPerEm;
        int count = 1;

        _isFlatAtBaseline = bottom < 0.0f && bottom > -overshoot;
        heights[0] = rows[0] = 0.0f;

        foreach (float height in candidates)
        {
            if (height > top || height <= heights[count - 1] || height * _scale < 1.0f)
                continue;

            bool isOvershoot = count > 1 && height - heights[count - 1] < overshoot;
            rows[count] = isOvershoot ? rows[count - 1] : MathF.Round(height * _scale);
            heights[count++] = height;
        }

        _heights = heights[..count].ToArray();
        _rows = rows[..count].ToArray();
    }

    /// <summary>Scales an outline from font units to pixels.</summary>
    /// <returns>The outline, which the caller disposes.</returns>
    public SKPath Align(SKPath outline)
    {
        var aligned = new SKPath { FillType = outline.FillType };
        using SKPath.RawIterator segments = outline.CreateRawIterator();
        Span<SKPoint> points = stackalloc SKPoint[4];

        for (SKPathVerb verb = segments.Next(points); verb != SKPathVerb.Done; verb = segments.Next(points))
        {
            switch (verb)
            {
                case SKPathVerb.Move:
                    aligned.MoveTo(Align(points[0]));
                    break;

                case SKPathVerb.Line:
                    aligned.LineTo(Align(points[1]));
                    break;

                case SKPathVerb.Quad:
                    aligned.QuadTo(Align(points[1]), Align(points[2]));
                    break;

                case SKPathVerb.Conic:
                    aligned.ConicTo(Align(points[1]), Align(points[2]), segments.ConicWeight());
                    break;

                case SKPathVerb.Cubic:
                    aligned.CubicTo(Align(points[1]), Align(points[2]), Align(points[3]));
                    break;

                case SKPathVerb.Close:
                    aligned.Close();
                    break;
            }
        }

        return aligned;
    }

    private SKPoint Align(SKPoint point) => new(point.X * _scale, -GetRow(-point.Y));

    private float GetRow(float height)
    {
        if (height <= _heights[0])
            return _isFlatAtBaseline ? _rows[0] : _rows[0] + (height - _heights[0]) * _scale;

        int upper = 1;

        while (upper < _heights.Length && height > _heights[upper])
            upper++;

        if (upper == _heights.Length)
            return _rows[^1] + (height - _heights[^1]) * _scale;

        float share = (height - _heights[upper - 1]) / (_heights[upper] - _heights[upper - 1]);
        return _rows[upper - 1] + share * (_rows[upper] - _rows[upper - 1]);
    }
}
