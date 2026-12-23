#nullable enable

using System.Windows;
using System.Windows.Media;
using TombLib.WPF;

namespace TombEditor.Features.Map2D;

/// <summary>
/// The colors of the depth bar, all in this one place. The colors of the rooms in it are the view colors of the user.
/// </summary>
/// <remarks>
/// The bar lies on the sheet of the 2D map, whose color is a view color and does not follow the theme of the application, so these colors do not
/// follow the theme either.
/// </remarks>
internal sealed class DepthBarPalette
{
    /// <summary>Gets the colors that the bar has on a light sheet.</summary>
    public static DepthBarPalette Default { get; } = new();

    private DepthBarPalette() { }

    /// <summary>Gets the face of the bar.</summary>
    public SolidColorBrush Background { get; } = BrushHelpers.CreateFrozenBrush(Color.FromRgb(245, 245, 245));

    /// <summary>Gets the outline of the bar and of its rooms, the depth marks beside it and their numbers.</summary>
    public SolidColorBrush Outline { get; } = BrushHelpers.CreateFrozenBrush(Color.FromArgb(245, 80, 80, 80));

    /// <summary>Gets the line at each click of height.</summary>
    public Pen HeightLine { get; } = BrushHelpers.CreateFrozenPen(Color.FromRgb(220, 220, 220), 1.0);

    /// <summary>Gets the thick line at each height that has a number.</summary>
    public SolidColorBrush HeightMark { get; } = BrushHelpers.CreateFrozenBrush(Color.FromRgb(200, 200, 200));

    /// <summary>Gets the line between two rooms that a portal connects.</summary>
    public DottedLine Portal { get; } = new(Colors.Black);

    /// <summary>Gets the arrows and the numbers of the chosen range.</summary>
    public Pen SelectionLimit { get; } = BrushHelpers.CreateFrozenPen(Color.FromArgb(220, 40, 0, 120), 4.0);

    /// <summary>Gets the chosen range.</summary>
    public SolidColorBrush Selection { get; } = BrushHelpers.CreateFrozenBrush(Color.FromArgb(40, 40, 0, 120));

    /// <summary>Gets the veil over the rooms outside of the chosen range.</summary>
    public SolidColorBrush OutsideVeil { get; } = BrushHelpers.CreateFrozenBrush(Color.FromArgb(180, 240, 240, 240));

    /// <summary>Gets the hatch over a locked room, which the rooms of the map have too: dark stripes with free ones between them.</summary>
    public Brush LockedHatch { get; } = CreateHatch(Color.FromArgb(50, 20, 20, 20));

    private static DrawingBrush CreateHatch(Color color)
    {
        // Five of eight pixels are tinted, along the upward diagonal.
        var stripes = new StreamGeometry();

        using (StreamGeometryContext context = stripes.Open())
        {
            context.BeginFigure(new Point(3.0, 0.0), isFilled: true, isClosed: true);
            context.PolyLineTo([new Point(8.0, 0.0), new Point(0.0, 8.0), new Point(0.0, 3.0)], isStroked: false, isSmoothJoin: false);
            context.BeginFigure(new Point(8.0, 3.0), isFilled: true, isClosed: true);
            context.PolyLineTo([new Point(8.0, 8.0), new Point(3.0, 8.0)], isStroked: false, isSmoothJoin: false);
        }

        var brush = new DrawingBrush(new GeometryDrawing(BrushHelpers.CreateFrozenBrush(color), null, stripes))
        {
            TileMode = TileMode.Tile,
            Viewport = new Rect(0.0, 0.0, 8.0, 8.0),
            ViewportUnits = BrushMappingMode.Absolute,
            Viewbox = new Rect(0.0, 0.0, 8.0, 8.0),
            ViewboxUnits = BrushMappingMode.Absolute
        };

        brush.Freeze();

        return brush;
    }
}
