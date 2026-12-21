#nullable enable

using System;
using System.Globalization;
using System.Numerics;
using System.Windows;
using System.Windows.Media;
using TombLib;
using TombLib.LevelData;
using TombLib.WPF;

namespace TombEditor.Features.DockableViews.SectorOptionsPanel;

// Rendering. The per-sector shape painting is shared with the resize-room preview
// through SectorTileRenderer.
public partial class Panel2DGrid
{
    protected override void OnRenderSizeChanged(SizeChangedInfo sizeInfo)
    {
        base.OnRenderSizeChanged(sizeInfo);
        CoerceViewOffset();
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        var editor = _editor;
        var room = Room;

        if (editor is null || room is null)
        {
            DrawDesignPlaceholder(dc);
            return;
        }

        try
        {
            var totalArea = GetVisualAreaTotal();
            var roomArea = GetVisualAreaRoom();
            var gridDimensions = GetGridDimensions();
            double gridStep = GetGridStep();
            var roomSize = room.SectorSize;

            if (gridStep <= 0.0)
                return;

            var resources = new SectorTileRenderer.Resources();
            dc.DrawRectangle(resources.GetBrush(editor.Configuration.UI_ColorScheme.Color2DBackground), null, totalArea);

            for (int x = 0; x < roomSize.X; x++)
            {
                for (int z = 0; z < roomSize.Y; z++)
                {
                    var tileRect = new Rect(
                        roomArea.X + (x * gridStep),
                        roomArea.Y + ((roomSize.Y - 1 - z) * gridStep),
                        gridStep,
                        gridStep);

                    SectorTileRenderer.PaintSectorTile(dc, editor, room, resources, tileRect, x, z);
                }
            }

            DrawGridLines(dc, totalArea, gridDimensions);
            DrawSelection(dc, editor, room, resources);
        }
        catch (Exception exc)
        {
            logger.Error(exc, "An exception occurred while drawing the 2D grid.");
        }
    }

    private static void DrawGridLines(DrawingContext dc, Rect totalArea, VectorInt2 gridDimensions)
    {
        var gridArea = GetGridLineArea(totalArea);
        dc.DrawGridLines(GridPen, gridArea, gridDimensions.X, gridDimensions.Y);
        dc.DrawRectangleInside(BorderPen, totalArea);
    }

    private void DrawSelection(DrawingContext dc, Editor editor, Room room, SectorTileRenderer.Resources resources)
    {
        if (editor.SelectedSectors.Valid)
        {
            Vector4 color = editor.Configuration.UI_ColorScheme.ColorSelection;
            SectorRegion region = editor.SelectedSectors.Region;

            if (region.IsWholeRectangle)
                dc.DrawRectangleInside(resources.GetPen(color, 2.0), ToVisualCoord(region.Bounds));
            else
                DrawRegion(dc, region, color, resources);
        }

        if (editor.SelectedObject is SectorBasedObjectInstance instance && instance.Room == room)
        {
            var pen = instance is PortalInstance ? SelectedPortalPen : SelectedTriggerPen;
            dc.DrawRectangleInside(pen, ToVisualCoord(instance.Area));
        }
    }

    // A selection of another shape: a light fill over its sectors, so the holes read at once, and the outline along its border, inside the selected sectors as for a rectangle.
    private void DrawRegion(DrawingContext dc, SectorRegion region, Vector4 color, SectorTileRenderer.Resources resources)
    {
        const double OutlineThickness = 2.0;
        double thickness = Math.Min(OutlineThickness, GetGridStep() / 2.0);
        var fill = new StreamGeometry();
        var outline = new StreamGeometry();

        using (StreamGeometryContext fillContext = fill.Open())
        using (StreamGeometryContext outlineContext = outline.Open())
        {
            foreach (VectorInt2 sector in region.SectorsWidened())
            {
                Rect tile = ToVisualCoord(new RectangleInt2(sector, sector));
                AddRectangle(fillContext, tile);

                // The screen shows the higher Z at the top.
                if (!region.Contains(sector.X, sector.Y + 1))
                    AddRectangle(outlineContext, new Rect(tile.X, tile.Y, tile.Width, thickness));

                if (!region.Contains(sector.X, sector.Y - 1))
                    AddRectangle(outlineContext, new Rect(tile.X, tile.Bottom - thickness, tile.Width, thickness));

                if (!region.Contains(sector.X - 1, sector.Y))
                    AddRectangle(outlineContext, new Rect(tile.X, tile.Y, thickness, tile.Height));

                if (!region.Contains(sector.X + 1, sector.Y))
                    AddRectangle(outlineContext, new Rect(tile.Right - thickness, tile.Y, thickness, tile.Height));
            }
        }

        fill.Freeze();
        outline.Freeze();
        dc.DrawGeometry(resources.GetBrush(color with { W = color.W * SelectionFillOpacity }), null, fill);
        dc.DrawGeometry(resources.GetBrush(color), null, outline);
    }

    private static void AddRectangle(StreamGeometryContext context, Rect rectangle)
    {
        context.BeginFigure(rectangle.TopLeft, isFilled: true, isClosed: true);
        context.PolyLineTo([rectangle.TopRight, rectangle.BottomRight, rectangle.BottomLeft], isStroked: false, isSmoothJoin: false);
    }

    private void DrawDesignPlaceholder(DrawingContext dc)
    {
        dc.DrawRectangle(DesignPlaceholderBrush, BorderPen,
            new Rect(0.0, 0.0, ActualWidth, ActualHeight));

        dc.DrawCenteredText(
            "2D Grid",
            new Rect(0.0, 0.0, ActualWidth, ActualHeight),
            new Typeface("Segoe UI"),
            12.0,
            Brushes.Gray,
            VisualTreeHelper.GetDpi(this).PixelsPerDip,
            CultureInfo.InvariantCulture);
    }
}
