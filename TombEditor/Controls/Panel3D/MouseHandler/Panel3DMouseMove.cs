#nullable enable

using Keys = TombLib.Input.EditorKey;
using System.Drawing;
using System.Numerics;
using TombEditor.Controls.Panel3D.Gestures;
using TombEditor.Selection;
using TombLib;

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
            if (CanUseGizmo() && _gizmo?.MouseMoved(_viewProjection, GetRay(location.X, location.Y)) == true)
                return true;

            if (MoveBrush(location))
                return true;

            return _gesture?.Move(location) ?? false;
        }

        private bool OnMouseMovedNone(Point location)
        {
            if (_modes.Tool.ExtensionTool is { } extensionTool)
            {
                HoverExtensionTool(extensionTool, location);
                return false;
            }

            MoveBrush(location);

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
