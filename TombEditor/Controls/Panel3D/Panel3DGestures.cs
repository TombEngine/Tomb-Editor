#nullable enable

using DragDropEffects = TombLib.Input.TransferEffects;
using System.Drawing;
using TombEditor.Controls.Panel3D.Gestures;
using TombLib.LevelData;

namespace TombEditor.Controls.Panel3D
{
    // The gesture of the left button. The press chooses it; the moves, the release and an interruption only pass on to it.
    internal partial class Panel3D
    {
        private IViewportGesture? _gesture;

        /// <summary>
        /// Gets whether the user is in the middle of a gesture with the left button that selects, edits or drags something. A press that only acts on its release and the movement of the camera are none.
        /// </summary>
        public bool IsGestureRunning => _gesture is not null || _toolHandler.Engaged || _gizmoEnabled || _brushEngaged;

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
            _toolHandler.Disengage();

            if (_gesture?.ChangeTool() == false)
                _gesture = null;
        }

        private SectorStrokeGesture CreateSectorStroke(EditorToolType tool, Room room, PickingResultSector picking)
        {
            var pressed = new PointedSector(picking.Pos, picking.BelongsToFloor);
            bool startsOnFloor = _toolHandler.BelongsToFloor(picking, room);

            return tool == EditorToolType.Flatten
                ? new FlattenGesture(_selection, _undo, _edits, GetPointedSector, InvalidateRoom, room, pressed, startsOnFloor)
                : new GeometryPaintGesture(_selection, _document, _undo, _edits, GetPointedSector, InvalidateRoom, tool, room, pressed, startsOnFloor);
        }

        private PointedSector? GetPointedSector(Point location)
            => DoPicking(GetRay(location.X, location.Y)) is PickingResultSector sector ? new PointedSector(sector.Pos, sector.BelongsToFloor) : null;

        private void DragObjectOut(ObjectInstance instance)
        {
            Update();
            DoDragDrop(instance, DragDropEffects.Copy);
        }
    }
}
