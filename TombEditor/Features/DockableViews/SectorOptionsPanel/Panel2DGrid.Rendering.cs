#nullable enable

using System;
using System.Globalization;
using System.Numerics;
using System.Windows;
using System.Windows.Media;
using TombEditor.ExtensionHosting;
using TombEditor.SectorEditing;
using TombEditor.Settings;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.Rendering;
using TombLib.WPF;
using TombLib.WPF.Theming;

namespace TombEditor.Features.DockableViews.SectorOptionsPanel;

// Rendering. The per-sector shape painting is shared with the resize-room preview
// through SectorTileRenderer.
public partial class Panel2DGrid
{
    private readonly FlatMarkPainter _markPainter = new();

    protected override void OnRenderSizeChanged(SizeChangedInfo sizeInfo)
    {
        base.OnRenderSizeChanged(sizeInfo);
        CoerceViewOffset();
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        var room = Room;

        if (_actions is null || _settings is null || _coloring is null || room is null)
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
            ColorScheme colors = _colors!.Value;
            bool probeThroughPortals = _settings.Get(InterfaceSettings.ProbeAttributesThroughPortals);
            dc.DrawRectangle(resources.GetBrush(colors.Color2DBackground), null, totalArea);

            for (int x = 0; x < roomSize.X; x++)
            {
                for (int z = 0; z < roomSize.Y; z++)
                {
                    var tileRect = new Rect(
                        roomArea.X + (x * gridStep),
                        roomArea.Y + ((roomSize.Y - 1 - z) * gridStep),
                        gridStep,
                        gridStep);

                    SectorTileRenderer.PaintSectorTile(dc, _coloring.Info, colors, probeThroughPortals, room, resources, tileRect, x, z);
                }
            }

            DrawDetachedHalves(dc, room);
            DrawGridLines(dc, totalArea, gridDimensions);
            DrawSelection(dc, _actions, room, resources);

            if (_marks?.OnGrid.TryGetValue(room, out LevelMarks.FlatMarks? marks) == true)
                DrawMarks(dc, marks, colors, roomArea, gridStep);
        }
        catch (Exception exc)
        {
            logger.Error(exc, "An exception occurred while drawing the 2D grid.");
        }
    }

    private void DrawMarks(DrawingContext dc, LevelMarks.FlatMarks marks, ColorScheme colors, Rect roomArea, double gridStep)
    {
        Color floor = colors.ColorFloor.ToWPFColor();
        Color usual = ColorContrast.GetRatio(Colors.Black, floor) >= ColorContrast.GetRatio(Colors.White, floor) ? Colors.Black : Colors.White;

        _markPainter.Draw(dc, marks, point => new Point(roomArea.X + (point.X * gridStep), roomArea.Bottom - (point.Y * gridStep)), usual, new Rect(RenderSize), VisualTreeHelper.GetDpi(this));
    }

    // The step halves that are detached, which the sector colours do not tell apart from a flat step: a light tint over the triangle of a floor's step half and an outline of a
    // ceiling's, in the colour of the step half outline of the 3D view.
    private void DrawDetachedHalves(DrawingContext dc, Room room)
    {
        var floors = new StreamGeometry();
        var ceilings = new StreamGeometry();

        using (StreamGeometryContext floorContext = floors.Open())
        using (StreamGeometryContext ceilingContext = ceilings.Open())
        {
            for (int x = 0; x < room.NumXSectors; x++)
            {
                for (int z = 0; z < room.NumZSectors; z++)
                {
                    (SectorEdge? floor, SectorEdge? ceiling) = HalfMarkers.DetachedStepCorners(room.Sectors[x, z]);

                    if (floor is null && ceiling is null)
                        continue;

                    Rect tile = ToVisualCoord(new RectangleInt2(x, z, x, z));

                    if (floor is { } floorCorner)
                        AddPolygon(floorContext, HalfTriangle(tile, floorCorner), isStroked: false);

                    if (ceiling is { } ceilingCorner)
                        AddPolygon(ceilingContext, HalfTriangle(tile, ceilingCorner), isStroked: true);
                }
            }
        }

        floors.Freeze();
        ceilings.Freeze();
        dc.DrawGeometry(DetachedFloorHalfBrush, null, floors);
        dc.DrawGeometry(null, DetachedCeilingHalfPen, ceilings);
    }

    private static void DrawGridLines(DrawingContext dc, Rect totalArea, VectorInt2 gridDimensions)
    {
        var gridArea = GetGridLineArea(totalArea);
        dc.DrawGridLines(GridPen, gridArea, gridDimensions.X, gridDimensions.Y);
        dc.DrawRectangleInside(BorderPen, totalArea);
    }

    private void DrawSelection(DrawingContext dc, SectorGridActions actions, Room room, SectorTileRenderer.Resources resources)
    {
        if (actions.Sectors.Valid)
        {
            Vector4 color = _colors!.Value.ColorSelection;
            SectorRegion region = actions.Sectors.Region;

            if (region.IsWholeRectangle && !region.HasHalves)
                dc.DrawRectangleInside(resources.GetPen(color, 2.0), ToVisualCoord(region.Bounds));
            else
                DrawRegion(dc, region, room, color, resources);
        }

        if (actions.SelectedObject is SectorBasedObjectInstance instance && instance.Room == room)
        {
            var pen = instance is PortalInstance ? SelectedPortalPen : SelectedTriggerPen;
            dc.DrawRectangleInside(pen, ToVisualCoord(instance.Area));
        }
    }

    // A selection of another shape or with halves: a light fill over its sectors, so the holes read at once, and the outline along its border, inside the selected sectors as for a
    // rectangle. A half is filled and outlined as its triangle; the floor and the ceiling halves look the same.
    private void DrawRegion(DrawingContext dc, SectorRegion region, Room room, Vector4 color, SectorTileRenderer.Resources resources)
    {
        const double OutlineThickness = 2.0;
        double thickness = Math.Min(OutlineThickness, GetGridStep() / 2.0);
        var fill = new StreamGeometry();
        var outline = new StreamGeometry();
        var halves = new StreamGeometry();

        using (StreamGeometryContext fillContext = fill.Open())
        using (StreamGeometryContext outlineContext = outline.Open())
        using (StreamGeometryContext halvesContext = halves.Open())
        {
            SectorRegion resolved = region.Resolve(room);

            foreach (SectorCell cell in resolved.Cells)
            {
                VectorInt2 sector = cell.Position;
                Rect tile = ToVisualCoord(new RectangleInt2(sector, sector));

                if (cell.Part.IsHalf)
                {
                    Point[] triangle = HalfTriangle(tile, cell.Part.Corner);
                    AddPolygon(fillContext, triangle, isStroked: false);
                    AddPolygon(halvesContext, triangle, isStroked: true);
                    continue;
                }

                AddRectangle(fillContext, tile);

                // The screen shows the higher Z at the top.
                if (!FillsSide(resolved, sector.X, sector.Y + 1, SectorEdge.XpZn, SectorEdge.XnZn))
                    AddRectangle(outlineContext, new Rect(tile.X, tile.Y, tile.Width, thickness));

                if (!FillsSide(resolved, sector.X, sector.Y - 1, SectorEdge.XnZp, SectorEdge.XpZp))
                    AddRectangle(outlineContext, new Rect(tile.X, tile.Bottom - thickness, tile.Width, thickness));

                if (!FillsSide(resolved, sector.X - 1, sector.Y, SectorEdge.XpZp, SectorEdge.XpZn))
                    AddRectangle(outlineContext, new Rect(tile.X, tile.Y, thickness, tile.Height));

                if (!FillsSide(resolved, sector.X + 1, sector.Y, SectorEdge.XnZp, SectorEdge.XnZn))
                    AddRectangle(outlineContext, new Rect(tile.Right - thickness, tile.Y, thickness, tile.Height));
            }
        }

        fill.Freeze();
        outline.Freeze();
        halves.Freeze();
        dc.DrawGeometry(resources.GetBrush(color with { W = color.W * SelectionFillOpacity }), null, fill);
        dc.DrawGeometry(resources.GetBrush(color), null, outline);
        dc.DrawGeometry(null, resources.GetPen(color, thickness), halves);
    }

    // Whether the sector beside a whole selected sector fills the side that they share, so the outline needs no edge there: a whole sector does, a half only when its triangle has a
    // leg on that side, that is when its corner is one of the two corners of the side.
    private static bool FillsSide(SectorRegion region, int x, int z, SectorEdge first, SectorEdge second)
    {
        SectorPart part = region.PartAt(x, z);
        return part.IsHalf ? part.Corner == first || part.Corner == second : part.IsWhole;
    }

    private static void AddRectangle(StreamGeometryContext context, Rect rectangle)
        => AddPolygon(context, [rectangle.TopLeft, rectangle.TopRight, rectangle.BottomRight, rectangle.BottomLeft], isStroked: false);

    private static void AddPolygon(StreamGeometryContext context, Point[] points, bool isStroked)
    {
        context.BeginFigure(points[0], isFilled: true, isClosed: true);
        context.PolyLineTo(points[1..], isStroked, isSmoothJoin: false);
    }

    // The triangle of a half on the screen, which shows the higher Z at the top: its corner at the right angle and the two corners beside it.
    private static Point[] HalfTriangle(Rect tile, SectorEdge corner)
    {
        Point[] corners = [tile.TopLeft, tile.TopRight, tile.BottomRight, tile.BottomLeft];

        // The corners of the screen follow the order of the sector edges: XnZp, XpZp, XpZn, XnZn.
        int index = (int)corner;
        return [corners[(index + 3) % 4], corners[index], corners[(index + 1) % 4]];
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
