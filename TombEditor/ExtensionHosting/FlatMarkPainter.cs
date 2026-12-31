#nullable enable

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using System.Windows;
using System.Windows.Media;
using TombEditor.Extensions;
using TombEditor.Features.Map2D;
using TombLib.LevelData;
using TombLib.WPF;
using Vector = System.Windows.Vector;

namespace TombEditor.ExtensionHosting;

/// <summary>
/// Draws the texts, lines and boxes of extensions in a view that looks at the level from above, and keeps the pens and the shaped texts for the next time. Horizontal and vertical lines are whole pixels.
/// </summary>
internal sealed class FlatMarkPainter
{
    private const double LineThickness = 2.0;
    private const double FontSize = 12.0;

    // How far a line goes on outside of the view, so that nobody sees where it was cut.
    private const double CutDistance = 4 * LineThickness;

    // From the point to its text.
    private const double TextDistance = 4.0;

    // The head of an arrow, which grows with its line and takes at most a part of a short one.
    private const double HeadLength = 12.0;
    private const double HeadHalfWidth = 0.4;
    private const double HeadMaxPart = 0.3;

    // An extension can show other texts all the time.
    private const int MostKeptTexts = 10_000;
    private const int MostKeptPens = 1_000;

    private static readonly Typeface s_typeface = new("Segoe UI");

    private readonly Dictionary<(Color Color, double Thickness), Pen> _pens = [];
    private readonly Dictionary<(string Text, Color Color, double PixelsPerDip), DrawnText> _texts = [];

    /// <summary>Draws the marks of a room.</summary>
    /// <param name="dc">Where to draw.</param>
    /// <param name="marks">The marks.</param>
    /// <param name="toView">Gives the place in the view of a point of the room, which is measured in sectors.</param>
    /// <param name="usual">The color of the marks that have none.</param>
    /// <param name="visible">The part of the view that is seen.</param>
    /// <param name="dpi">The scale of the screen.</param>
    public void Draw(DrawingContext dc, LevelMarks.FlatMarks marks, Func<Vector2, Point> toView, Color usual, Rect visible, DpiScale dpi)
    {
        var lines = new PixelLines(dc, dpi);

        // WPF draws nothing of a geometry with a line whose ends are extremely far away, so all lines are cut.
        Rect cut = Rect.Inflate(visible, CutDistance, CutDistance);

        foreach (LevelBox box in marks.Boxes)
        {
            var area = new Rect(Clamp(Place(box.Corner), cut), Clamp(Place(box.Opposite), cut));

            if (area.IntersectsWith(visible))
                lines.DrawOutline(GetPen(GetColor(box.Color)).Brush, LineThickness, area);
        }

        // One drawing for all slanted lines of a color takes much less time than one for each line.
        var slanted = new Dictionary<Color, List<(Point From, Point To)>>();

        foreach (LevelMarks.PlacedLine placed in marks.Lines)
        {
            if (!placed.ToMarkLine().TryGetEnds(placed.Room, out Vector3 start, out Vector3 end))
                continue;

            (Point tail, Point tip) = (Place(start - placed.Room.WorldPos), Place(end - placed.Room.WorldPos));

            if (Cut(tail, tip, cut) is not var (from, to))
                continue;

            Color color = GetColor(placed.Line.Color);

            if (placed.Line.Style is { } style)
            {
                // The arrow is where the line ends, and not where the view does.
                DrawArrow(dc, color, style.Width, from, to, hasHead: style.HasArrow && to == tip);
                continue;
            }

            if (from.X == to.X)
                lines.DrawVertical(GetPen(color).Brush, LineThickness, from.X, from.Y, to.Y);
            else if (from.Y == to.Y)
                lines.DrawHorizontal(GetPen(color).Brush, LineThickness, from.X, to.X, from.Y);
            else if (slanted.TryGetValue(color, out List<(Point, Point)>? others))
                others.Add((from, to));
            else
                slanted.Add(color, [(from, to)]);
        }

        foreach ((Color color, List<(Point From, Point To)> ends) in slanted)
            dc.DrawGeometry(null, GetPen(color), CreateGeometry(ends));

        foreach (LevelLabel label in marks.Labels)
        {
            Point place = Place(label.PositionInRoom);

            double reach = FontSize * (1 + label.Text.AsSpan().Count('\n'));

            // A text whose point is a little outside can still reach in, but shaping all the others would take long.
            if (place.X > visible.Right || place.Y < visible.Top - reach || place.Y > visible.Bottom + reach)
                continue;

            DrawnText text = GetText(label.Text, GetColor(label.Color), dpi.PixelsPerDip);

            if (place.X + TextDistance + text.Width < visible.Left)
                continue;

            dc.PushTransform(new TranslateTransform(place.X + TextDistance, place.Y - (text.Height / 2.0)));
            dc.DrawDrawing(text.Drawing);
            dc.Pop();
        }

        Point Place(Vector3 position)
            => toView(new Vector2(position.X, position.Z) / Level.SectorSizeUnit);

        Color GetColor(Vector3? color)
            => color?.ToClampedWPFColor() ?? usual;
    }

    private void DrawArrow(DrawingContext dc, Color color, double width, Point from, Point to, bool hasHead)
    {
        Vector way = to - from;

        if (way.Length <= 0.0)
            return;

        double head = hasHead ? Math.Min(HeadLength + width, way.Length * HeadMaxPart) : 0.0;

        way.Normalize();

        Point neck = to - (way * head);
        Vector across = new Vector(-way.Y, way.X) * (head * HeadHalfWidth);

        dc.DrawLine(GetPen(color, width), from, neck);

        if (hasHead)
            dc.DrawGeometry(GetPen(color).Brush, null, CreateTriangle(neck - across, neck + across, to));
    }

    private static StreamGeometry CreateTriangle(Point a, Point b, Point c)
    {
        var geometry = new StreamGeometry();

        using (StreamGeometryContext context = geometry.Open())
        {
            context.BeginFigure(a, isFilled: true, isClosed: true);
            context.LineTo(b, isStroked: false, isSmoothJoin: false);
            context.LineTo(c, isStroked: false, isSmoothJoin: false);
        }

        geometry.Freeze();

        return geometry;
    }

    // The part of a line that is in an area, or null for none.
    private static (Point From, Point To)? Cut(Point from, Point to, Rect area)
        => CutAxis(from.X, from.Y, to.X, to.Y, area.Left, area.Right) is var (left, y, right, otherY) && CutAxis(y, left, otherY, right, area.Top, area.Bottom) is var (top, x, bottom, otherX)
            ? (new Point(x, top), new Point(otherX, bottom))
            : null;

    // Cuts a line between two values of one axis. An end that is cut is exactly at the edge, also when the line is so long that its share up to there cannot be told from that up to the other edge.
    private static (double From, double FromSide, double To, double ToSide)? CutAxis(double from, double fromSide, double to, double toSide, double least, double greatest)
    {
        if (Math.Max(from, to) < least || Math.Min(from, to) > greatest)
            return null;

        (double start, double startSide) = Cut(from, fromSide);
        (double end, double endSide) = Cut(to, toSide);

        return (start, startSide, end, endSide);

        (double Place, double Side) Cut(double place, double side)
        {
            double edge = Math.Clamp(place, least, greatest);

            return edge == place ? (place, side) : (edge, fromSide + ((edge - from) / (to - from) * (toSide - fromSide)));
        }
    }

    private static Point Clamp(Point point, Rect area)
        => new(Math.Clamp(point.X, area.Left, area.Right), Math.Clamp(point.Y, area.Top, area.Bottom));

    private static StreamGeometry CreateGeometry(List<(Point From, Point To)> lines)
    {
        var geometry = new StreamGeometry();

        using (StreamGeometryContext context = geometry.Open())
        {
            foreach ((Point from, Point to) in lines)
            {
                context.BeginFigure(from, isFilled: false, isClosed: false);
                context.LineTo(to, isStroked: true, isSmoothJoin: false);
            }
        }

        geometry.Freeze();

        return geometry;
    }

    private Pen GetPen(Color color, double thickness = LineThickness)
    {
        if (_pens.TryGetValue((color, thickness), out Pen? pen))
            return pen;

        if (_pens.Count >= MostKeptPens)
            _pens.Clear();

        return _pens[(color, thickness)] = BrushHelpers.CreateFrozenPen(color, thickness);
    }

    private DrawnText GetText(string text, Color color, double pixelsPerDip)
    {
        if (_texts.TryGetValue((text, color, pixelsPerDip), out DrawnText? shaped))
            return shaped;

        if (_texts.Count >= MostKeptTexts)
            _texts.Clear();

        var formatted = new FormattedText(text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, s_typeface, FontSize, BrushHelpers.CreateFrozenBrush(color), pixelsPerDip);
        var drawing = new DrawingGroup();

        using (DrawingContext dc = drawing.Open())
            dc.DrawText(formatted, new Point());

        drawing.Freeze();

        return _texts[(text, color, pixelsPerDip)] = new DrawnText(drawing, formatted.Width, formatted.Height);
    }

    // A FormattedText lays out its lines each time it is drawn, its drawing does not.
    private sealed record DrawnText(Drawing Drawing, double Width, double Height);
}
