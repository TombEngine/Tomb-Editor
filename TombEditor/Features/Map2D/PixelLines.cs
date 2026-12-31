#nullable enable

using System;
using System.Windows;
using System.Windows.Media;
using TombLib.WPF;

namespace TombEditor.Features.Map2D;

/// <summary>
/// Draws the horizontal and vertical lines of the 2D map on whole pixels of the screen, at any scale of the screen. A line covers the pixel at its
/// end too, so that two lines that meet close their corner.
/// </summary>
/// <remarks>
/// A line that WPF draws between two pixels is smeared over both of them, and it ends short of the corner. On a room of a few pixels per sector that
/// looks like a soft outline with round corners.
/// </remarks>
/// <param name="dc">Where to draw.</param>
/// <param name="dpi">The scale of the screen.</param>
internal readonly struct PixelLines(DrawingContext dc, DpiScale dpi)
{
    /// <summary>Gets the pixels that a thickness gets, which are one at least.</summary>
    /// <param name="thickness">The thickness, in device-independent units.</param>
    /// <param name="scale">The scale of the screen.</param>
    /// <returns>The number of pixels.</returns>
    public static int PixelsOf(double thickness, double scale)
        => Math.Max(1, (int)Math.Floor((thickness * scale) + 0.001));

    /// <summary>Draws a horizontal line.</summary>
    /// <param name="brush">The brush.</param>
    /// <param name="thickness">The thickness, in device-independent units.</param>
    /// <param name="x0">One end.</param>
    /// <param name="x1">The other end.</param>
    /// <param name="y">The height of the line.</param>
    public void DrawHorizontal(Brush brush, double thickness, double x0, double x1, double y)
    {
        int width = PixelsOf(thickness, dpi.DpiScaleY);

        DrawPixels(brush, PixelX(Math.Min(x0, x1)) - (width / 2), PixelY(y) - (width / 2), PixelX(Math.Max(x0, x1)) - (width / 2) + width, PixelY(y) - (width / 2) + width);
    }

    /// <summary>Draws a vertical line.</summary>
    /// <param name="brush">The brush.</param>
    /// <param name="thickness">The thickness, in device-independent units.</param>
    /// <param name="x">The place of the line.</param>
    /// <param name="y0">One end.</param>
    /// <param name="y1">The other end.</param>
    public void DrawVertical(Brush brush, double thickness, double x, double y0, double y1)
    {
        int width = PixelsOf(thickness, dpi.DpiScaleX);

        DrawPixels(brush, PixelX(x) - (width / 2), PixelY(Math.Min(y0, y1)) - (width / 2), PixelX(x) - (width / 2) + width, PixelY(Math.Max(y0, y1)) - (width / 2) + width);
    }

    /// <summary>Draws a dotted horizontal line, one pixel thick at the scale 1.</summary>
    /// <param name="line">The kind of line.</param>
    /// <param name="x0">One end.</param>
    /// <param name="x1">The other end.</param>
    /// <param name="y">The height of the line.</param>
    public void DrawHorizontal(DottedLine line, double x0, double x1, double y)
    {
        Pen pen = line.PenAt(dpi.DpiScaleX);
        double middle = MiddleY(y, pen);

        dc.DrawLine(pen, new Point(PixelX(Math.Min(x0, x1)) / dpi.DpiScaleX, middle), new Point((PixelX(Math.Max(x0, x1)) + 1) / dpi.DpiScaleX, middle));
    }

    /// <summary>Draws a dotted vertical line, one pixel thick at the scale 1.</summary>
    /// <param name="line">The kind of line.</param>
    /// <param name="x">The place of the line.</param>
    /// <param name="y0">One end.</param>
    /// <param name="y1">The other end.</param>
    public void DrawVertical(DottedLine line, double x, double y0, double y1)
    {
        Pen pen = line.PenAt(dpi.DpiScaleX);
        double middle = MiddleX(x, pen);

        dc.DrawLine(pen, new Point(middle, PixelY(Math.Min(y0, y1)) / dpi.DpiScaleY), new Point(middle, (PixelY(Math.Max(y0, y1)) + 1) / dpi.DpiScaleY));
    }

    /// <summary>Draws the outline of an area.</summary>
    /// <param name="brush">The brush.</param>
    /// <param name="thickness">The thickness, in device-independent units.</param>
    /// <param name="area">The area.</param>
    public void DrawOutline(Brush brush, double thickness, Rect area)
    {
        DrawHorizontal(brush, thickness, area.Left, area.Right, area.Top);
        DrawHorizontal(brush, thickness, area.Left, area.Right, area.Bottom);
        DrawVertical(brush, thickness, area.Left, area.Top, area.Bottom);
        DrawVertical(brush, thickness, area.Right, area.Top, area.Bottom);
    }

    /// <summary>Fills an area with its edges on whole pixels, so that areas that touch neither overlap nor leave a gap.</summary>
    /// <param name="brush">The brush.</param>
    /// <param name="corner">One corner.</param>
    /// <param name="opposite">The opposite corner.</param>
    public void Fill(Brush brush, Point corner, Point opposite)
        => DrawPixels(brush, PixelX(Math.Min(corner.X, opposite.X)), PixelY(Math.Min(corner.Y, opposite.Y)), PixelX(Math.Max(corner.X, opposite.X)), PixelY(Math.Max(corner.Y, opposite.Y)));

    private void DrawPixels(Brush brush, double left, double top, double right, double bottom)
        => dc.DrawRectangle(brush, null, new Rect(new Point(left / dpi.DpiScaleX, top / dpi.DpiScaleY), new Point(right / dpi.DpiScaleX, bottom / dpi.DpiScaleY)));

    private double PixelX(double x)
        => Math.Floor((x * dpi.DpiScaleX) + 0.5);

    private double PixelY(double y)
        => Math.Floor((y * dpi.DpiScaleY) + 0.5);

    private double MiddleX(double x, Pen pen)
        => MiddleOf(PixelX(x), pen, dpi.DpiScaleX);

    private double MiddleY(double y, Pen pen)
        => MiddleOf(PixelY(y), pen, dpi.DpiScaleY);

    // The middle of the pixels of a line, where WPF wants the line of a pen.
    private static double MiddleOf(double pixel, Pen pen, double scale)
    {
        int width = PixelsOf(pen.Thickness, scale);

        return (pixel - (width / 2) + (width / 2.0)) / scale;
    }
}

/// <summary>
/// A dotted line whose dots are whole pixels of the screen, for <see cref="PixelLines"/>.
/// </summary>
/// <param name="color">The color of the dots.</param>
internal sealed class DottedLine(Color color)
{
    private Pen? _pen;
    private double _scale;

    /// <summary>Gets the pen for a scale of the screen; the last one is kept.</summary>
    /// <param name="scale">The scale.</param>
    /// <returns>The frozen pen.</returns>
    public Pen PenAt(double scale)
    {
        if (_pen is not null && _scale == scale)
            return _pen;

        var pen = new Pen(BrushHelpers.CreateFrozenBrush(color), PixelLines.PixelsOf(1.0, scale) / scale)
        {
            DashStyle = new DashStyle([1.0, 1.0], 0.0),
            DashCap = PenLineCap.Flat
        };

        pen.Freeze();
        (_pen, _scale) = (pen, scale);

        return pen;
    }
}
