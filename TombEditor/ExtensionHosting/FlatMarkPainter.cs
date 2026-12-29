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

namespace TombEditor.ExtensionHosting;

/// <summary>
/// Draws the texts, lines and boxes of extensions in a view that looks at the level from above, and keeps the pens and the shaped texts for the next time. Horizontal and vertical lines are whole pixels.
/// </summary>
internal sealed class FlatMarkPainter
{
    private const double LineThickness = 2.0;
    private const double FontSize = 12.0;

    // From the point to its text.
    private const double TextDistance = 4.0;

    // An extension can show other texts all the time.
    private const int MostKeptTexts = 10_000;
    private const int MostKeptPens = 1_000;

    private static readonly Typeface s_typeface = new("Segoe UI");

    private readonly Dictionary<Color, Pen> _pens = [];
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

        foreach (LevelBox box in marks.Boxes)
        {
            var area = new Rect(Place(box.Corner), Place(box.Opposite));

            if (area.IntersectsWith(visible))
                lines.DrawOutline(GetPen(GetColor(box.Color)).Brush, LineThickness, area);
        }

        // One drawing for all slanted lines of a color takes much less time than one for each line.
        var slanted = new Dictionary<Color, List<(Point From, Point To)>>();

        foreach (LevelLine line in marks.Lines)
        {
            Point from = Place(line.From);
            Point to = Place(line.To);

            if (!new Rect(from, to).IntersectsWith(visible))
                continue;

            Color color = GetColor(line.Color);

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

    private Pen GetPen(Color color)
    {
        if (_pens.TryGetValue(color, out Pen? pen))
            return pen;

        if (_pens.Count >= MostKeptPens)
            _pens.Clear();

        return _pens[color] = BrushHelpers.CreateFrozenPen(color, LineThickness);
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
