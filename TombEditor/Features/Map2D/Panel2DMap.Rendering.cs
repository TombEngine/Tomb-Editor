#nullable disable

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Numerics;
using System.Windows;
using System.Windows.Media;
using TombEditor.ExtensionHosting;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.WPF;

namespace TombEditor.Features.Map2D
{
    // Rendering.
    public partial class Panel2DMap
    {
        // The colors of extensions, through which the one of the room can be seen.
        private const float _markOpacity = 0.6f;

        private readonly Dictionary<(Color, Color, bool), Brush> _hatchBrushCache = new();
        private readonly FlatMarkPainter _markPainter = new();

        protected override void OnRenderSizeChanged(SizeChangedInfo sizeInfo)
        {
            base.OnRenderSizeChanged(sizeInfo);

            if (!_viewInitialized && ActualWidth > 0 && ActualHeight > 0)
            {
                ResetView();
                _viewInitialized = true;
            }

            InvalidateVisual();
        }

        protected override void OnRender(DrawingContext dc)
        {
            if (_disposed || _rooms?.Selected is not [{ } firstSelected, ..] selected)
            {
                DrawDesignPlaceholder(dc);
                return;
            }

            _drawnSelection = selected;

            try
            {
                DpiScale dpi = VisualTreeHelper.GetDpi(this);
                double pixelsPerDip = dpi.PixelsPerDip;
                var lines = new PixelLines(dc, dpi);
                var fullRect = new Rect(0, 0, ActualWidth, ActualHeight);
                Rect barArea = _depthBar.GetBarArea(ControlSize);

                Rectangle2 visibleArea = FromVisualCoord(fullRect);
                dc.DrawRectangle(_palette.Sheet, null, fullRect);

                // Draw hidden rooms
                float currentRangeMin = Clicks.FromWorld(firstSelected.Position.Y) + Clicks.FromWorld(firstSelected.GetLowestCorner());
                float currentRangeMax = Clicks.FromWorld(firstSelected.Position.Y) + Clicks.FromWorld(firstSelected.GetHighestCorner());
                List<Room> sortedRoomList = _rooms.Level.GetVerticallyAscendingRoomList(room =>
                    room.Position.X + room.NumXSectors >= visibleArea.Start.X && room.Position.X <= visibleArea.End.X &&
                    room.Position.Z + room.NumZSectors >= visibleArea.Start.Y && room.Position.Z <= visibleArea.End.Y).ToList();

                bool drewAny = false;
                foreach (Room room in sortedRoomList)
                    if (!_depthBar.CheckRoom(room)) // Check if the room fits the depth bar criterion
                    {
                        drewAny = true;
                        DrawRoom(lines, room, currentRangeMin, currentRangeMax, true, false);
                    }
                if (drewAny)
                    dc.DrawRectangle(_palette.SheetVeil, null, fullRect); // Make the rooms in the background appear faded

                // The line at each tenth sector comes last: far out, the other lines are so close to it that they would cover it
                DrawGridLines(lines, _palette.GridLine, _lineThickness, 1);
                DrawGridLines(lines, _palette.TenthGridLine, _palette.TenthGridLineThickness, 10);

                // Draw visible rooms
                foreach (Room room in sortedRoomList)
                    if (_depthBar.CheckRoom(room)) // Check if the room fits the depth bar criterion
                        DrawRoom(lines, room, currentRangeMin, currentRangeMax, true, true);

                foreach ((Room room, LevelMarks.FlatMarks marks) in _marks.OnMap)
                    if (room.ExistsInLevel && _depthBar.CheckRoom(room))
                        _markPainter.Draw(dc, marks, point => ToVisualCoord(point + new Vector2(room.SectorPos.X, room.SectorPos.Y)), _palette.RoomOutline.Color, fullRect, dpi);

                // Draw probe positions with digits
                for (int i = 0; i < _depthBar.DepthProbes.Count; ++i)
                {
                    Point depthProbeVisualPos = ToVisualCoord(_depthBar.DepthProbes[i].Position);

                    Map2DProbeColors probe = _palette.GetProbe(_depthBar.DepthProbes[i].Color);
                    dc.DrawEllipse(probe.Face, probe.Ring, depthProbeVisualPos, _probeRadius / 2, _probeRadius / 2);

                    var formatted = new FormattedText(i.ToString(), CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
                        DepthBar.ProbeTypeface, DepthBar.ProbeFontSize, probe.Ring.Brush, pixelsPerDip);
                    dc.DrawText(formatted, new Point(depthProbeVisualPos.X - formatted.Width / 2, depthProbeVisualPos.Y - formatted.Height / 2));

                    // Draw depth bar numbers
                    Rect groupArea = _depthBar.groupGetArea(barArea, i);
                    dc.DrawCenteredText(i.ToString(), new Rect(groupArea.X, 0, groupArea.Width, groupArea.Y),
                        DepthBar.ProbeTypeface, DepthBar.ProbeFontSize, probe.Text, pixelsPerDip, CultureInfo.CurrentCulture);
                }

                // Draw selection area
                if (_selectionArea != null)
                {
                    dc.DrawRectangle(_palette.SelectionArea, _palette.SelectionAreaOutline, ToVisualCoord(_selectionArea._area));
                }

                // Draw insertion contour data
                if (_insertionContourLineData != null)
                    foreach (var contourLineSegment in _insertionContourLineData)
                    {
                        // A side of a sector is horizontal or vertical.
                        Point start = ToVisualCoord(contourLineSegment.Start + _insertionCurrentOffset);
                        Point end = ToVisualCoord(contourLineSegment.End + _insertionCurrentOffset);

                        if (contourLineSegment.StartX == contourLineSegment.EndX)
                            lines.DrawVertical(_palette.RoomOutline, _lineThickness, start.X, start.Y, end.Y);
                        else
                            lines.DrawHorizontal(_palette.RoomOutline, _lineThickness, start.X, end.X, start.Y);
                    }

                // Draw depth bar
                Vector2 cursorPos = FromVisualCoord(_lastMousePosition);
                _depthBar.Draw(dc, ControlSize, cursorPos, GetRoomBrush, dpi);
            }
            catch (Exception exc)
            {
                logger.Error(exc, "An exception occured while drawing the 2D map.");
            }
            finally
            {
                _drawnSelection = null;
            }
        }

        private void DrawRoom(PixelLines lines, Room room, float currentRangeMin, float currentRangeMax, bool drawFilled, bool drawOutline)
        {
            int width = room.NumXSectors;
            int height = room.NumZSectors;
            if (drawFilled)
            {
                // Fill area of room with rectangular stripes
                List<Rect> rectangles = new();
                for (int z = 1; z < height - 1; ++z)
                {
                    int previousRectangleCount = rectangles.Count;
                    for (int x = 1; x < width - 1; ++x)
                        if (room.Sectors[x, z].Type == SectorType.Floor)
                        {
                            int xBegin = x;
                            // Search for the next sector without a wall
                            for (; x < width - 1; ++x)
                                if (room.Sectors[x, z].Type != SectorType.Floor)
                                    break;
                            rectangles.Add(new Rect(xBegin, z, x - xBegin, 1));
                        }

                    // Try to combine rectangle with the rectangle of the previous row
                    if (rectangles.Count >= 2 && previousRectangleCount + 1 == rectangles.Count)
                    {
                        Rect previousRectangle = rectangles[rectangles.Count - 2];
                        Rect thisRectangle = rectangles[rectangles.Count - 1];
                        if (thisRectangle.X == previousRectangle.X &&
                            thisRectangle.Width == previousRectangle.Width &&
                            thisRectangle.Top == previousRectangle.Bottom)
                        {
                            rectangles.RemoveAt(rectangles.Count - 1);
                            previousRectangle.Height += 1;
                            rectangles[rectangles.Count - 1] = previousRectangle;
                        }
                    }
                }

                // Draw the rectangular stripes
                if (rectangles.Count > 0)
                {
                    SolidColorBrush brush = _palette.Room;
                    if (Clicks.FromWorld(room.Position.Y) + Clicks.FromWorld(room.GetHighestCorner()) <= currentRangeMin)
                        brush = _palette.RoomBelow;
                    if (Clicks.FromWorld(room.Position.Y) + Clicks.FromWorld(room.GetLowestCorner()) >= currentRangeMax)
                        brush = _palette.RoomAbove;
                    Brush brush2 = GetRoomBrush(room, brush);
                    foreach (var rect in rectangles)
                        FillSectors(lines, brush2, room, rect);
                    if (room.Properties.Locked)
                        foreach (var rect in rectangles)
                            FillSectors(lines, _palette.LockedHatch, room, rect);
                }
            }

            if (drawOutline && _marks.Areas.TryGetValue(room, out List<LevelMarks.ColoredArea> areas))
            {
                foreach (LevelMarks.ColoredArea mark in areas)
                {
                    // The room can be smaller than it was when its sectors got their colors.
                    int endX = Math.Min(mark.Area.X1 + 1, width);
                    int endZ = Math.Min(mark.Area.Y1 + 1, height);

                    if (endX > mark.Area.X0 && endZ > mark.Area.Y0)
                        FillSectors(lines, mark.Color.ToWPFBrush(_markOpacity), room, new Rect(mark.Area.X0, mark.Area.Y0, endX - mark.Area.X0, endZ - mark.Area.Y0));
                }
            }

            if (drawOutline)
            {
                // Determine outlines of room; the sides of neighboring sectors that are alike make one line
                for (int z = 1; z < height; ++z)
                {
                    int start = 1;
                    OutlineKind kind = OutlineKind.None;

                    for (int x = 1; x <= width; ++x)
                    {
                        OutlineKind next = x < width ? GetOutline(room.Sectors[x, z - 1], room.Sectors[x, z]) : OutlineKind.None;

                        if (next == kind)
                            continue;

                        DrawOutline(lines, kind, room, start, z, x, z);
                        (start, kind) = (x, next);
                    }
                }

                for (int x = 1; x < width; ++x)
                {
                    int start = 1;
                    OutlineKind kind = OutlineKind.None;

                    for (int z = 1; z <= height; ++z)
                    {
                        OutlineKind next = z < height ? GetOutline(room.Sectors[x - 1, z], room.Sectors[x, z]) : OutlineKind.None;

                        if (next == kind)
                            continue;

                        DrawOutline(lines, kind, room, x, start, x, z);
                        (start, kind) = (z, next);
                    }
                }
            }
        }

        private enum OutlineKind { None, Border, Portal }

        private static OutlineKind GetOutline(Sector first, Sector second)
        {
            if (first.IsAnyWall == second.IsAnyWall)
                return OutlineKind.None;

            return first.WallPortal != null || second.WallPortal != null ? OutlineKind.Portal : OutlineKind.Border;
        }

        // The ends are corners of sectors of the room, and one of the two coordinates is the same for both.
        private void DrawOutline(PixelLines lines, OutlineKind kind, Room room, int x0, int z0, int x1, int z1)
        {
            if (kind == OutlineKind.None)
                return;

            Point start = ToVisualCoord(new Vector2(x0 + room.SectorPos.X, z0 + room.SectorPos.Y));
            Point end = ToVisualCoord(new Vector2(x1 + room.SectorPos.X, z1 + room.SectorPos.Y));

            if (kind == OutlineKind.Portal)
            {
                if (x0 == x1)
                    lines.DrawVertical(_palette.RoomPortal, start.X, start.Y, end.Y);
                else
                    lines.DrawHorizontal(_palette.RoomPortal, start.X, end.X, start.Y);
            }
            else if (x0 == x1)
                lines.DrawVertical(_palette.RoomOutline, _lineThickness, start.X, start.Y, end.Y);
            else
                lines.DrawHorizontal(_palette.RoomOutline, _lineThickness, start.X, end.X, start.Y);
        }

        private void FillSectors(PixelLines lines, Brush brush, Room room, Rect sectors)
            => lines.Fill(brush,
                ToVisualCoord(new Vector2((float)sectors.Left + room.SectorPos.X, (float)sectors.Top + room.SectorPos.Y)),
                ToVisualCoord(new Vector2((float)sectors.Right + room.SectorPos.X, (float)sectors.Bottom + room.SectorPos.Y)));

        // Lines that come close together fade away, or they would fill the map with an uneven gray. Thick ones get thinner before.
        private void DrawGridLines(PixelLines lines, SolidColorBrush brush, double thickness, int step)
        {
            double distance = step * _viewScale;
            double opacity = Math.Clamp((distance / _nearestGridLines) - 1.0, 0.0, 1.0);

            if (opacity == 0.0)
                return;

            if (opacity < 1.0)
                brush = Map2DPalette.Fade(brush, opacity);

            thickness = Math.Min(thickness, distance / (_nearestGridLines * 2.0));

            Vector2 corner0 = Vector2.Clamp(FromVisualCoord(new Point()), new Vector2(0.0f), new Vector2(_mapSize));
            Vector2 corner1 = Vector2.Clamp(FromVisualCoord(new Point(ActualWidth, ActualHeight)), new Vector2(0.0f), new Vector2(_mapSize));
            Vector2 start = Vector2.Min(corner0, corner1);
            Vector2 end = Vector2.Max(corner0, corner1);
            Point gridStart = ToVisualCoord(new Vector2(0.0f));
            Point gridEnd = ToVisualCoord(new Vector2(_mapSize));

            for (int x = (int)(start.X / step) * step; x <= Math.Ceiling(end.X); x += step)
                lines.DrawVertical(brush, thickness, ToVisualCoord(new Vector2(x, 0)).X, gridStart.Y, gridEnd.Y);

            for (int y = (int)(start.Y / step) * step; y <= Math.Ceiling(end.Y); y += step)
                lines.DrawHorizontal(brush, thickness, gridStart.X, gridEnd.X, ToVisualCoord(new Vector2(0, y)).Y);
        }

        private Brush GetRoomBrush(Room room, Brush baseBrush)
        {
            // Handle room movement
            bool isBeingMoved =
                _roomsToMove != null && _roomsToMove.Contains(room) ||
                _depthBar.RoomsToMove != null && _depthBar.RoomsToMove.Contains(room);
            if (isBeingMoved)
                baseBrush = _palette.RoomMoved;

            // Handle room selection
            HashSet<Room> currentlySelectedRooms = _selectionArea?.GetRoomSelection(this);
            bool isSelected = _drawnSelection.Contains(room);
            bool willBeSelected = currentlySelectedRooms?.Contains(room) ?? isSelected;
            if (isSelected != willBeSelected)
            {
                if (baseBrush is SolidColorBrush solid)
                    return GetSelectionHatchBrush(_palette.RoomSelected.Color, solid.Color, isSelected);
                else
                    return baseBrush;
            }
            else if (isSelected)
                return _palette.RoomSelected;
            else
                return baseBrush;
        }

        private Brush GetSelectionHatchBrush(Color lineColor, Color backgroundColor, bool upward)
        {
            var key = (lineColor, backgroundColor, upward);
            if (_hatchBrushCache.TryGetValue(key, out var cached))
                return cached;

            var line = upward
                ? new LineGeometry(new Point(0, 6), new Point(6, 0))
                : new LineGeometry(new Point(0, 0), new Point(6, 6));

            var group = new DrawingGroup();
            group.Children.Add(new GeometryDrawing(BrushHelpers.CreateFrozenBrush(backgroundColor), null, new RectangleGeometry(new Rect(0, 0, 6, 6))));
            group.Children.Add(new GeometryDrawing(null, new Pen(BrushHelpers.CreateFrozenBrush(lineColor), 1.0), line));

            var brush = new DrawingBrush(group)
            {
                TileMode = TileMode.Tile,
                Viewport = new Rect(0, 0, 6, 6),
                ViewportUnits = BrushMappingMode.Absolute,
                Viewbox = new Rect(0, 0, 6, 6),
                ViewboxUnits = BrushMappingMode.Absolute
            };
            brush.Freeze();

            _hatchBrushCache[key] = brush;
            return brush;
        }

        private void DrawDesignPlaceholder(DrawingContext dc)
        {
            dc.DrawCenteredText("2D Room Rendering: Not Available!",
                new Rect(0.0, 0.0, ActualWidth, ActualHeight),
                new Typeface("Segoe UI"), 12.0, SystemColors.GrayTextBrush,
                VisualTreeHelper.GetDpi(this).PixelsPerDip, CultureInfo.CurrentCulture);
        }
    }
}
