#nullable enable

using Keys = TombLib.Input.EditorKey;
using System.Collections.Generic;
using System.Drawing;
using System.Numerics;
using TombEditor.Controls.Panel3D.Gestures;
using TombEditor.Selection;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums.Extensions;

namespace TombEditor.Controls.Panel3D
{
    internal partial class Panel3D
    {
        private bool OnMouseMovedRight(Point location, bool shift)
        {
            // Don't do anything while camera is animating!
            if (_movementTimer.Animating)
                return false;

            // Warp cursor
            var delta = View.CursorWarping ?
                WarpMouseCursor(location, _lastMousePosition) : Delta(location, _lastMousePosition);

            if (shift)
                Camera.MoveCameraPlane(new Vector3(delta.X, delta.Y, 0) *
                    View.NavigationSpeedMouseTranslate);
            else if (ModifierKeys.HasFlag(Keys.Control))
                Camera.Zoom((View.InvertMouseZoom ? delta.Y : -delta.Y) * View.NavigationSpeedMouseZoom);
            else
                Camera.Rotate(
                    delta.X * View.NavigationSpeedMouseRotate,
                   -delta.Y * View.NavigationSpeedMouseRotate);

            if (CanUseGizmo())
                _gizmo?.MouseMoved(_viewProjection, GetRay(location.X, location.Y)); // Update gizmo

            return true;
        }

        private bool OnMouseMovedLeft(Point location)
        {
            ISelectionService selection = _selection.Value;

            if (CanUseGizmo() && _gizmo?.MouseMoved(_viewProjection, GetRay(location.X, location.Y)) == true)
            {
                // Process gizmo
                return true;
            }
            else if (_modes.Tool.Tool >= EditorToolType.Drag && _toolHandler.Engaged)
            {
                var dragValue = _toolHandler.UpdateDragState(location.X, location.Y);

                if (dragValue.HasValue)
                {
                    if (_modes.Tool.Tool == EditorToolType.PortalDigger)
                    {
                        VectorInt3 move = VectorInt3.Zero;
                        VectorInt2 drag = VectorInt2.Zero;
                        Point invertedDragValue = new Point(dragValue.Value.X, -dragValue.Value.Y);
                        var currRoom = _toolHandler.ReferenceRoom;
                        RectangleInt2 resizeArea = new RectangleInt2(currRoom.LocalArea.Start, currRoom.LocalArea.End);
                        int[] resizeHeight = { currRoom.GetLowestCorner(), currRoom.GetHighestCorner() };
                        PortalDirection portalDirection;
                        int verticalPrecision = ModifierKeys.HasFlag(Keys.Shift) ? _document.Value.IncrementReference : _document.Value.IncrementReference * 4;

                        if (_toolHandler.ReferencePicking.IsVerticalPlane)
                            portalDirection = PortalInstance.GetOppositeDirection
                                             (PortalInstance.GetDirection
                                             (_toolHandler.ReferencePicking.Face.GetDirection()));
                        else
                        {
                            portalDirection = _toolHandler.ReferencePicking.BelongsToFloor ? PortalDirection.Floor : PortalDirection.Ceiling;
                            move = new VectorInt3(0, dragValue.Value.Y * verticalPrecision, 0);
                        }

                        switch (portalDirection)
                        {
                            case PortalDirection.Floor:
                            case PortalDirection.Ceiling:
                                var newHeight = -dragValue.Value.Y * verticalPrecision;
                                if (resizeHeight[1] - resizeHeight[0] + (portalDirection == PortalDirection.Floor ? newHeight : -newHeight) <= 0)
                                    return false;  // Limit inward dragging

                                resizeHeight[0] = portalDirection == PortalDirection.Floor ? 0 : newHeight;
                                resizeHeight[1] = portalDirection == PortalDirection.Floor ? newHeight : 0;
                                break;

                            case PortalDirection.WallNegativeX:
                            case PortalDirection.WallPositiveX:
                                drag = new VectorInt2(TranslateCameraMouseMovement(invertedDragValue, true), 0);
                                if (portalDirection == PortalDirection.WallNegativeX)
                                    resizeArea.Start += drag;
                                else
                                    resizeArea.End += drag;
                                break;

                            case PortalDirection.WallNegativeZ:
                            case PortalDirection.WallPositiveZ:
                                drag = new VectorInt2(0, TranslateCameraMouseMovement(invertedDragValue));
                                if (portalDirection == PortalDirection.WallNegativeZ)
                                    resizeArea.Start += drag;
                                else
                                    resizeArea.End += drag;
                                break;
                        }

                        // Only resize if any dimension is bigger than 3 and less than 32
                        if (resizeArea.Size.X > 1 && resizeArea.Size.Y > 1 && resizeArea.Size.X < 32 && resizeArea.Size.Y < 32)
                        {
                            bool? operateOnFloor = null;
                            if (_toolHandler.ReferencePicking.IsVerticalPlane) operateOnFloor = true;
                            currRoom.Resize(_document.Value.Level, resizeArea, resizeHeight[0], resizeHeight[1], operateOnFloor);
                            _edits.RoomMoves.Move(currRoom.Versions, move);
                            if (_toolHandler.ReferenceRoom == selection.Room!)
                                selection.HighlightSectors(new SectorSelection() { Region = _toolHandler.ReferenceRoom.LocalArea });
                        }
                    }

                    return true;
                }
            }
            else
            {
                if (HandleBrushMouseMove(location))
                    return true;

                if (_gesture is not null)
                    return _gesture.Move(location);
            }

            return false;
        }

        private bool OnMouseMovedNone(Point location)
        {
            HandleBrushMouseMove(location);

            if (_modes.Tool.Tool != EditorToolType.GridPaint)
                return false;

            // Disable highlight in lighting mode, if option is set
            if (!MayTexture)
                return false;

            int addToSelection = GridPaintGesture.GetBlockSize(_modes.Tool.GridSize) - 1;
            ISelectionService selection = _selection.Value;

            PickingResultSector? newSectorPicking = DoPicking(GetRay(location.X, location.Y)) as PickingResultSector;
            if (newSectorPicking != null)
            {
                VectorInt2 pos = newSectorPicking.Pos;
                var newSelection = new SectorSelection
                {
                    Start = new VectorInt2(pos.X, pos.Y),
                    End = new VectorInt2(pos.X, pos.Y) + VectorInt2.One * addToSelection
                };

                if (selection.HighlightedSectors != newSelection)
                {
                    selection.HighlightSectors(newSelection);
                    return true;
                }
            }
            else if (selection.HighlightedSectors != SectorSelection.None)
            {
                selection.HighlightSectors(SectorSelection.None);
            }

            return false;
        }
    }
}
