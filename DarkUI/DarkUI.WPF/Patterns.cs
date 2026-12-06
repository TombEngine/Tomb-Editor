using System;
using System.Windows;
using System.Windows.Media;

namespace DarkUI.WPF;

/// <summary>
/// Brushes of patterns that belong to the content of a view and not to the theme. The checkerboard is the one that a picture with transparency is drawn over: the same everywhere, so the
/// pixels that are see-through read the same in every window.
/// </summary>
public static class Patterns
{
    // The two greys of the classic alpha checkerboard.
    private static readonly Color s_dark = Color.FromRgb(0x66, 0x66, 0x66);
    private static readonly Color s_light = Color.FromRgb(0x99, 0x99, 0x99);

    /// <summary>Creates the checkerboard brush for a cell size. It is frozen. <c>Pattern_Checkerboard</c> of <c>Patterns.xaml</c> is the same brush for a cell of 8 px.</summary>
    /// <param name="cellSize">The side of one cell, in device-independent pixels.</param>
    /// <returns>A frozen tiling brush; the top left cell is the light one.</returns>
    public static DrawingBrush CreateCheckerboard(double cellSize)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(cellSize);

        double tile = cellSize * 2.0;
        var dark = new SolidColorBrush(s_dark);
        var light = new SolidColorBrush(s_light);

        dark.Freeze();
        light.Freeze();

        var lightCells = new GeometryGroup();

        lightCells.Children.Add(new RectangleGeometry(new Rect(0, 0, cellSize, cellSize)));
        lightCells.Children.Add(new RectangleGeometry(new Rect(cellSize, cellSize, cellSize, cellSize)));

        var group = new DrawingGroup();

        group.Children.Add(new GeometryDrawing(dark, null, new RectangleGeometry(new Rect(0, 0, tile, tile))));
        group.Children.Add(new GeometryDrawing(light, null, lightCells));
        group.Freeze();

        var brush = new DrawingBrush(group)
        {
            Stretch = Stretch.None,
            TileMode = TileMode.Tile,
            Viewport = new Rect(0, 0, tile, tile),
            ViewportUnits = BrushMappingMode.Absolute
        };

        brush.Freeze();

        return brush;
    }
}
