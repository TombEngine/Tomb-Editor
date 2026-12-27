#nullable enable

using DragDropEffects = TombLib.Input.TransferEffects;
using Keys = TombLib.Input.EditorKey;
using System.Drawing;
using TombEditor.Commands;
using TombEditor.Controls.Panel3D.Gestures;
using TombEditor.Notifications;
using TombEditor.SectorEditing;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums.Extensions;
using TombLib.Utils;

namespace TombEditor.Controls.Panel3D
{
    // The gesture of the left button. The press chooses it; the moves, the release and an interruption only pass on to it.
    internal partial class Panel3D
    {
        private IViewportGesture? _gesture;

        /// <summary>
        /// Gets whether the user is in the middle of a gesture with the left button that selects, edits or drags something. A press that only acts on its release and the movement of the camera are none.
        /// </summary>
        public bool IsGestureRunning => _gesture is not null || _gizmoEnabled;

        private void BeginGesture(IViewportGesture gesture)
        {
            CancelGesture();
            _gesture = gesture;
            gesture.Begin();
        }

        private void EndGesture()
            => TakeGesture()?.End();

        private void CancelGesture()
            => TakeGesture()?.Cancel();

        // The gesture is gone before it ends, so what it does then finds the view without one.
        private IViewportGesture? TakeGesture()
        {
            IViewportGesture? gesture = _gesture;

            _gesture = null;
            return gesture;
        }

        // Another tool, mode or room ends what the old tool was doing.
        private void ChangeToolOfGesture()
        {
            if (_gesture?.ChangeTool() == false)
                _gesture = null;
        }

        private SectorStrokeGesture CreateSectorStroke(EditorToolType tool, Room room, PickingResultSector picking)
        {
            var pressed = GetPointedSector(picking);
            bool startsOnFloor = Grab(room, picking).BelongsToFloor;

            return tool == EditorToolType.Flatten
                ? new FlattenGesture(_selection, _undo, _edits, GetPointedSector, InvalidateRoom, room, pressed, startsOnFloor)
                : new GeometryPaintGesture(_selection, _document, _undo, _edits, GetPointedSector, InvalidateRoom, tool, room, pressed, startsOnFloor);
        }

        private HeightDragGesture CreateHeightDrag(Point location, Room room, PickingResultSector picking)
            => new(_selection, _modes, _document, _undo, _edits, _view, InvalidateRoom, _modes.Tool.Tool, room, location, Grab(room, picking));

        private static GrabbedFace Grab(Room room, PickingResultSector picking)
            => new(room, picking.Pos, picking.Face, picking.VerticalCoord);

        // Makes a room at the pressed side of the selected sectors. The drag after it changes the size of the new room.
        private void BeginPortalDig(Point location, Room room, PickingResultSector picking)
        {
            PortalDirection direction = picking.IsVerticalPlane
                ? PortalInstance.GetOppositeDirection(PortalInstance.GetDirection(picking.Face.GetDirection()))
                : picking.BelongsToFloor ? PortalDirection.Floor : PortalDirection.Ceiling;

            int step = _document.Value.IncrementReference;
            int depth = picking.IsVerticalPlane ? 1 : ModifierKeys.HasFlag(Keys.Shift) ? step : step * 4;
            bool selects = !ModifierKeys.HasFlag(Keys.Control);
            bool flattens = !picking.IsVerticalPlane && ModifierKeys.HasFlag(Keys.Alt);
            Room? newRoom = null;

            CommandRefusedException.ReportOn(_notifications, () => newRoom = _edits.AdjoiningRooms.Make(room, _selection.Value.Sectors, direction, false, depth, selects, flattens));

            if (newRoom is null)
                return;

            BeginGesture(new PortalDigGesture(_selection, _document, _edits, _view, InvalidateRoom, TranslateCameraMouseMovement, newRoom, location, direction));

            if (!ShowPortals && !ShowAllRooms)
                _notifications.NotifyOrClear("Parent is invisible. Turn on Draw Portals mode.", PopupType.Info);
        }

        private PointedSector? GetPointedSector(Point location)
            => DoPicking(GetRay(location.X, location.Y)) is PickingResultSector sector ? GetPointedSector(sector) : null;

        private static PointedSector GetPointedSector(PickingResultSector picking)
            => new(picking.Pos, picking.Face);

        // The sector that a stroke of a texture tool paints on a move, or null while a key is held or something else is under way.
        private PointedSector? GetPaintedSector(Point location)
            => MayTexture && _modes.Action is null && ModifierKeys == Keys.None ? GetPointedSector(location) : null;

        // In the lighting mode the user chooses whether the texture tools work.
        private bool MayTexture => _modes.Mode != EditorMode.Lighting || View.AllowTexturingInLightingMode;

        private void DragObjectOut(ObjectInstance instance)
        {
            Update();
            DoDragDrop(instance, DragDropEffects.Copy);
        }
    }
}
