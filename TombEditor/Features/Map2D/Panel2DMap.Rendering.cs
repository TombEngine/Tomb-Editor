#nullable disable

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Numerics;
using System.Windows;
using System.Windows.Media;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.WPF;

namespace TombEditor.Features.Map2D
{
    // Rendering.
    public partial class Panel2DMap
    {
        private readonly Dictionary<(Color, Color, bool), Brush> _hatchBrushCache = new();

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
            if (_editor?.Level == null || _editor.SelectedRoom == null)
            {
                DrawDesignPlaceholder(dc);
                return;
            }

            try
            {
                DpiScale dpi = VisualTreeHelper.GetDpi(this);
                double pixelsPerDip = dpi.PixelsPerDip;
                var lines = new PixelLines(dc, dpi);
                var fullRect = new Rect(0, 0, ActualWidth, ActualHeight);
                Rect barArea = _depthBar.GetBarArea(ControlSize);

                Rectangle2 visibleArea = FromVisualCoord(fullRect);
                dc.DrawRectangle(_backgroundColor.ToWPFBrush(), null, fullRect);

                // Draw hidden rooms
                float currentRangeMin = Clicks.FromWorld(_editor.SelectedRoom.Position.Y) + Clicks.FromWorld(_editor.SelectedRoom.GetLowestCorner());
                float currentRangeMax = Clicks.FromWorld(_editor.SelectedRoom.Position.Y) + Clicks.FromWorld(_editor.SelectedRoom.GetHighestCorner());
                List<Room> sortedRoomList = _editor.Level.GetVerticallyAscendingRoomList(room =>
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
                    dc.DrawRectangle(_backgroundColor.ToWPFBrush(0.7f), null, fullRect); // Make the rooms in the background appear faded

                // Draw grid lines
                Vector2 GridLines0 = FromVisualCoord(new Point());
                Vector2 GridLines1 = FromVisualCoord(new Point(ActualWidth, ActualHeight));
                Vector2 GridLinesStart = Vector2.Min(GridLines0, GridLines1);
                Vector2 GridLinesEnd = Vector2.Max(GridLines0, GridLines1);
                GridLinesStart = Vector2.Clamp(GridLinesStart, new Vector2(0.0f), new Vector2(_mapSize));
                GridLinesEnd = Vector2.Clamp(GridLinesEnd, new Vector2(0.0f), new Vector2(_mapSize));
                System.Drawing.Point GridLinesStartInt = new((int)Math.Floor(GridLinesStart.X), (int)Math.Floor(GridLinesStart.Y));
                System.Drawing.Point GridLinesEndInt = new((int)Math.Ceiling(GridLinesEnd.X), (int)Math.Ceiling(GridLinesEnd.Y));

                Point gridStart = ToVisualCoord(new Vector2(0.0f));
                Point gridEnd = ToVisualCoord(new Vector2(_mapSize));

                for (int x = GridLinesStartInt.X; x <= GridLinesEndInt.X; ++x)
                    lines.DrawVertical(_gridBrush, GetGridThickness(x), ToVisualCoord(new Vector2(x, 0)).X, gridStart.Y, gridEnd.Y);

                for (int y = GridLinesStartInt.Y; y <= GridLinesEndInt.Y; ++y)
                    lines.DrawHorizontal(_gridBrush, GetGridThickness(y), gridStart.X, gridEnd.X, ToVisualCoord(new Vector2(0, y)).Y);

                // Draw visible rooms
                foreach (Room room in sortedRoomList)
                    if (_depthBar.CheckRoom(room)) // Check if the room fits the depth bar criterion
                        DrawRoom(lines, room, currentRangeMin, currentRangeMax, true, true);

                // Draw probe positions with digits
                for (int i = 0; i < _depthBar.DepthProbes.Count; ++i)
                {
                    Point depthProbeVisualPos = ToVisualCoord(_depthBar.DepthProbes[i].Position);

                    Color probeColor = _depthBar.DepthProbes[i].Color;
                    Brush probeBrush = BrushHelpers.CreateFrozenBrush(MixWith(probeColor, Colors.White, 0.765));
                    Pen probePen = BrushHelpers.CreateFrozenPen(MixWith(probeColor, Colors.White, 0.05), 2.0);
                    dc.DrawEllipse(probeBrush, probePen, depthProbeVisualPos, _probeRadius / 2, _probeRadius / 2);

                    Color textColor = MixWith(probeColor, Colors.White, 0.05);
                    Brush probeTextBrush = BrushHelpers.CreateFrozenBrush(textColor);

                    var formatted = new FormattedText(i.ToString(), CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
                        DepthBar.ProbeTypeface, DepthBar.ProbeFontSize, probeTextBrush, pixelsPerDip);
                    dc.DrawText(formatted, new Point(depthProbeVisualPos.X - formatted.Width / 2, depthProbeVisualPos.Y - formatted.Height / 2));

                    // Draw depth bar numbers
                    Rect groupArea = _depthBar.groupGetArea(barArea, i);
                    dc.DrawCenteredText(i.ToString(), new Rect(groupArea.X, 0, groupArea.Width, groupArea.Y),
                        DepthBar.ProbeTypeface, DepthBar.ProbeFontSize, probeTextBrush, pixelsPerDip, CultureInfo.CurrentCulture);
                }

                // Draw selection area
                if (_selectionArea != null)
                {
                    dc.DrawRectangle(_selectionAreaBrush, _selectionAreaPen, ToVisualCoord(_selectionArea._area));
                }

                // Draw insertion contour data
                if (_insertionContourLineData != null)
                    foreach (var contourLineSegment in _insertionContourLineData)
                    {
                        // A side of a sector is horizontal or vertical.
                        Point start = ToVisualCoord(contourLineSegment.Start + _insertionCurrentOffset);
                        Point end = ToVisualCoord(contourLineSegment.End + _insertionCurrentOffset);

                        if (contourLineSegment.StartX == contourLineSegment.EndX)
                            lines.DrawVertical(_roomBorderPen.Brush, _roomBorderPen.Thickness, start.X, start.Y, end.Y);
                        else
                            lines.DrawHorizontal(_roomBorderPen.Brush, _roomBorderPen.Thickness, start.X, end.X, start.Y);
                    }

                // Draw depth bar
                Vector2 cursorPos = FromVisualCoord(_lastMousePosition);
                _depthBar.Draw(dc, ControlSize, cursorPos, GetRoomBrush, dpi);
            }
            catch (Exception exc)
            {
                logger.Error(exc, "An exception occured while drawing the 2D map.");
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
                    Brush brush = _roomsNormalBrush;
                    if (Clicks.FromWorld(room.Position.Y) + Clicks.FromWorld(room.GetHighestCorner()) <= currentRangeMin)
                        brush = _roomsNormalBelowBrush;
                    if (Clicks.FromWorld(room.Position.Y) + Clicks.FromWorld(room.GetLowestCorner()) >= currentRangeMax)
                        brush = _roomsNormalAboveBrush;
                    Brush brush2 = GetRoomBrush(room, brush);
                    foreach (var rect in rectangles)
                        FillSectors(lines, brush2, room, rect);
                    if (room.Properties.Locked)
                        foreach (var rect in rectangles)
                            FillSectors(lines, DepthBarPalette.Default.LockedHatch, room, rect);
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
                    lines.DrawVertical(_roomPortalLine, start.X, start.Y, end.Y);
                else
                    lines.DrawHorizontal(_roomPortalLine, start.X, end.X, start.Y);
            }
            else if (x0 == x1)
                lines.DrawVertical(_roomBorderPen.Brush, _roomBorderPen.Thickness, start.X, start.Y, end.Y);
            else
                lines.DrawHorizontal(_roomBorderPen.Brush, _roomBorderPen.Thickness, start.X, end.X, start.Y);
        }

        private void FillSectors(PixelLines lines, Brush brush, Room room, Rect sectors)
            => lines.Fill(brush,
                ToVisualCoord(new Vector2((float)sectors.Left + room.SectorPos.X, (float)sectors.Top + room.SectorPos.Y)),
                ToVisualCoord(new Vector2((float)sectors.Right + room.SectorPos.X, (float)sectors.Bottom + room.SectorPos.Y)));

        private static double GetGridThickness(int line)
            => line % 10 == 0 ? _gridThicknessThick : _gridThicknessThin;

        private Brush GetRoomBrush(Room room, Brush baseBrush)
        {
            // Handle room movement
            bool isBeingMoved =
                _roomsToMove != null && _roomsToMove.Contains(room) ||
                _depthBar.RoomsToMove != null && _depthBar.RoomsToMove.Contains(room);
            if (isBeingMoved)
                baseBrush = _roomsMovedBrush;

            // Handle room selection
            HashSet<Room> currentlySelectedRooms = _selectionArea?.GetRoomSelection(this);
            bool isSelected = _editor.SelectedRoomsContains(room);
            bool willBeSelected = currentlySelectedRooms?.Contains(room) ?? isSelected;
            if (isSelected != willBeSelected)
            {
                if (baseBrush is SolidColorBrush solid)
                    return GetSelectionHatchBrush(_roomsSelectedColor, solid.Color, isSelected);
                else
                    return baseBrush;
            }
            else if (isSelected)
                return _roomsSelectedBrush;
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
            dc.DrawRectangle(_designPlaceholderBrush, _roomBorderPen, new Rect(0.0, 0.0, ActualWidth, ActualHeight));
            dc.DrawCenteredText("2D Room Rendering: Not Available!",
                new Rect(0.0, 0.0, ActualWidth, ActualHeight),
                new Typeface("Segoe UI"), 12.0, Brushes.DarkGray,
                VisualTreeHelper.GetDpi(this).PixelsPerDip, CultureInfo.CurrentCulture);
        }

        private static Color MixWith(Color firstColor, Color secondColor, double mixFactor)
        {
            if (mixFactor > 1)
                mixFactor = 1;
            if (!(mixFactor >= 0))
                mixFactor = 0;
            return Color.FromArgb(
                (byte)Math.Round(firstColor.A * (1 - mixFactor) + secondColor.A * mixFactor),
                (byte)Math.Round(firstColor.R * (1 - mixFactor) + secondColor.R * mixFactor),
                (byte)Math.Round(firstColor.G * (1 - mixFactor) + secondColor.G * mixFactor),
                (byte)Math.Round(firstColor.B * (1 - mixFactor) + secondColor.B * mixFactor));
        }
    }
}
