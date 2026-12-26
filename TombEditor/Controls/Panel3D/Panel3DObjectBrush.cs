#nullable enable

using Keys = TombLib.Input.EditorKey;
using System;
using System.Drawing;
using System.Numerics;
using TombEditor.Features.Panel3D.ObjectBrush;
using TombEditor.Settings;
using TombLib;
using TombLib.LevelData;
using TombLib.Workbench.Settings;
using TombLib.WPF.Input;

namespace TombEditor.Controls.Panel3D
{
    internal partial class Panel3D
    {
        // Brush stroke state.
        private bool _brushEngaged;
        private Vector3? _lastBrushWorldPosition;
        private float? _lastBrushDirectionAngle;

        // Brush hover adjustment state.
        private bool _brushParamEngaged = false;
        private bool _brushParamDeadzoneExceeded = false;
        private Vector3? _brushParamPinPoint;
        private Vector2 _brushParamPinHoverPos;
        private Keys _brushWheelModifiers;
        private int _brushWheelRemainder;

        // Brush cursor state (replaces Editor cursor fields).
        private Vector3? _brushCursorPosition;
        private Room _brushCursorRoom;

        #region Ray and Picking Helpers

        // Compute world XZ position from a ray and picking distance.
        private static Vector3 GetWorldPositionFromRay(Ray ray, float distance)
        {
            return new Vector3(ray.Position.X + ray.Direction.X * distance, 0, ray.Position.Z + ray.Direction.Z * distance);
        }

        // Do floor-only picking and return world position and room, or null if no floor hit.
        private (Vector3 WorldPos, Room Room)? PickBrushFloorPosition(Point location)
        {
            var ray = GetRay(location.X, location.Y);

            var picking = DoPicking(ray, skipObjects: true) as PickingResultSector;
            if (picking == null || !picking.BelongsToFloor)
                return null;

            return (GetWorldPositionFromRay(ray, picking.Distance), picking.Room);
        }

        #endregion

        #region Brush Cursor State

        // Update brush cursor position for rendering overlay.
        private void SetBrushCursor(Vector3 worldPos, Room room)
        {
            float localX = worldPos.X - room.WorldPos.X;
            float localZ = worldPos.Z - room.WorldPos.Z;
            float? floorH = Helpers.GetFloorHeightAtPoint(room, localX, localZ);
            float y = floorH.HasValue ? (floorH.Value + room.WorldPos.Y) : room.WorldPos.Y;

            _brushCursorPosition = new Vector3(worldPos.X, y, worldPos.Z);
            _brushCursorRoom = room;
        }

        #endregion

        #region Mouse Handlers

        private void HandleBrushMouseUp()
        {
            Actions brush = _edits.Brush;

            if (_brushEngaged)
                brush.EndBrushStroke();

            _brushEngaged = false;
            _lastBrushWorldPosition = null;
            _lastBrushDirectionAngle = null;
            brush.MouseDirectionAngle = null;
        }

        // Returns true if the scroll event was consumed by the brush handler.
        internal bool HandleBrushWheelScroll(int delta, Point location, Keys modifiers)
        {
            if (_modes.Mode != EditorMode.ObjectPlacement || (modifiers & (Keys.Alt | Keys.Shift)) == 0)
            {
                _brushWheelRemainder = 0;
                return false;
            }

            if (_brushWheelModifiers != modifiers)
            {
                _brushWheelModifiers = modifiers;
                _brushWheelRemainder = 0;
            }

            // Consume partial wheel detents without passing them through to camera zoom.
            const int deltaPerDetent = 120;
            int steps = Math.DivRem(_brushWheelRemainder + delta, deltaPerDetent, out _brushWheelRemainder);

            if (steps == 0)
                return true;

            if (modifiers.HasFlag(Keys.Alt))
            {
                float rotation = _settings.Get(UiStateSettings.ObjectBrushRotation) + steps * Constants.AngleAdjustmentStep;
                rotation = ((rotation % 360.0f) + 360.0f) % 360.0f;
                _edits.Brush.MouseDirectionAngle = _lastBrushDirectionAngle = SetBrush(UiStateSettings.ObjectBrushRotation,
                    (float)(Math.Round(rotation / Constants.AngleAdjustmentStep) * Constants.AngleAdjustmentStep));
            }

            if (modifiers.HasFlag(Keys.Shift))
            {
                if (modifiers.HasFlag(Keys.Control))
                {
                    float density = _settings.Get(UiStateSettings.ObjectBrushDensity) + steps * 0.1f;
                    SetBrush(UiStateSettings.ObjectBrushDensity, Math.Clamp((float)Math.Round(density, 1), Constants.MinDensity, Constants.MaxDensity));
                }
                else
                {
                    float radius = _settings.Get(UiStateSettings.ObjectBrushRadius) + steps * Constants.RadiusAdjustmentStep;
                    SetBrush(UiStateSettings.ObjectBrushRadius,
                        Math.Clamp(radius, Constants.MinRadius * Level.SectorSizeUnit, Constants.MaxRadius * Level.SectorSizeUnit));
                }
            }

            _brushParamPinHoverPos = new Vector2(location.X, location.Y);
            _brushParamDeadzoneExceeded = false;
            _settingsAnnouncer.AnnounceObjectBrush();
            Invalidate();
            return true;
        }

        private void HandleObjectPlacementMouseDown(Point location)
        {
            var floorHit = PickBrushFloorPosition(location);
            if (!floorHit.HasValue)
                return;

            Room room = _selection.Value.Room!;

            if (_modes.Tool.Tool == EditorToolType.Fill)
            {
                // Fill executes immediately without brush engagement.
                _edits.Brush.ExecuteFill(room);
            }
            else
            {
                _brushEngaged = true;
                _lastBrushWorldPosition = _edits.Brush.BeginBrushStroke(room, floorHit.Value.WorldPos);
            }

            Invalidate();
        }

        // Returns true if the brush consumed the mouse move event (redraw needed).
        private bool HandleBrushMouseMove(Point location)
        {
            const float EraserQuantizationDistance = Level.SectorSizeUnit * 0.15f;

            EditorToolType tool = _modes.Tool.Tool;

            if (_modes.Mode != EditorMode.ObjectPlacement || tool == EditorToolType.Selection)
                return false;

            // When brush is not engaged, just update the cursor position for visual display.
            if (!_brushEngaged)
            {
                var hoverHit = PickBrushFloorPosition(location);
                if (hoverHit.HasValue)
                {
                    if (UpdateBrushParameters(location, hoverHit.Value.WorldPos))
                        return true;

                    SetBrushCursor(hoverHit.Value.WorldPos, hoverHit.Value.Room);
                    Invalidate();
                }

                return hoverHit.HasValue;
            }

            var floorHit = PickBrushFloorPosition(location);
            if (!floorHit.HasValue)
                return true;

            // Update visible cursor.
            SetBrushCursor(floorHit.Value.WorldPos, floorHit.Value.Room);

            // Eraser fires on fixed step; other tools quantize to avoid over-painting.
            float quantizationDistance = tool == EditorToolType.Eraser ? EraserQuantizationDistance : _settings.Get(UiStateSettings.ObjectBrushRadius);

            Actions brush = _edits.Brush;
            Room room = _selection.Value.Room!;

            // For Line tool, constrain movement to the rotation direction.
            // Use bounding box extent along the rotation axis for seamless spacing.
            if (tool == EditorToolType.Line)
            {
                if (!_lastBrushWorldPosition.HasValue)
                    return true;

                float rotRad = _settings.Get(UiStateSettings.ObjectBrushRotation) * (float)(Math.PI / 180.0);
                var rotDir = new Vector3((float)Math.Sin(rotRad), 0, (float)Math.Cos(rotRad));

                var delta = floorHit.Value.WorldPos - _lastBrushWorldPosition.Value;
                delta.Y = 0;

                float proj = Vector3.Dot(delta, rotDir);
                float spacing = brush.ComputeLineSpacing();

                if (proj < spacing)
                    return true;

                // Snap to exact one-step advance from the last anchor for gapless tiling.
                var snappedPos = _lastBrushWorldPosition.Value + rotDir * spacing;
                bool painted = brush.ContinueBrushStroke(room, snappedPos, null, spacing);

                if (painted)
                {
                    _lastBrushWorldPosition = snappedPos;
                    Invalidate();
                }
            }
            else
            {
                // Track mouse movement direction for FollowMouseDirection mode.
                UpdateMouseDirectionAngle(floorHit.Value.WorldPos);

                bool painted = brush.ContinueBrushStroke(room,
                    floorHit.Value.WorldPos, _lastBrushWorldPosition, quantizationDistance);

                if (painted)
                {
                    _lastBrushWorldPosition = floorHit.Value.WorldPos;
                    Invalidate();
                }
            }

            return true;
        }

        #endregion

        #region Mouse Direction Tracking

        private void UpdateMouseDirectionAngle(Vector3 currentPos)
        {
            if (!_lastBrushWorldPosition.HasValue)
                return;

            float dx = currentPos.X - _lastBrushWorldPosition.Value.X;
            float dz = currentPos.Z - _lastBrushWorldPosition.Value.Z;

            if (dx * dx + dz * dz <= 0.01f)
                return;

            float angle = (float)(Math.Atan2(dx, dz) * (180.0f / Math.PI));
            angle = ((angle % 360.0f) + 360.0f) % 360.0f;

            if (_lastBrushDirectionAngle.HasValue)
            {
                float diff = ((angle - _lastBrushDirectionAngle.Value + 540.0f) % 360.0f) - 180.0f;
                _lastBrushDirectionAngle = ((_lastBrushDirectionAngle.Value + diff * 0.35f) % 360.0f + 360.0f) % 360.0f;
            }
            else
                _lastBrushDirectionAngle = angle;

            _edits.Brush.MouseDirectionAngle = _lastBrushDirectionAngle;
        }

        #endregion

        #region Parameter Handling

        // Adjusts ObjectBrush parameters based on modifier keys held during hover or brush stroke.
        // Alt: rotation tracks mouse movement direction.
        // Shift: radius = distance from pinned center to current cursor position.
        // Ctrl+Shift: density scales with distance from pin point.
        // Returns true if any parameter was modified.

        internal bool UpdateBrushParameters(Point location, Vector3 cursorWorldPos)
        {
            if (KeyboardState.ModifierKeys.HasFlag(Keys.Shift) ||
                KeyboardState.ModifierKeys.HasFlag(Keys.Alt))
            {
                if (!_brushParamEngaged)
                {
                    _brushParamPinPoint = cursorWorldPos;
                    _brushParamEngaged = true;
                    _brushParamPinHoverPos = new Vector2(location.X, location.Y);
                }
            }
            else
            {
                _brushParamEngaged = false;
                _brushParamDeadzoneExceeded = false;
                return false;
            }

            float screenDistance = Vector2.Distance(new Vector2(location.X, location.Y), _brushParamPinHoverPos);

            // Skip parameter update until the cursor has moved past the deadzone from the pin point.
            // Once exceeded, keep updating even if cursor moves back inside the deadzone.
            if (!_brushParamDeadzoneExceeded)
            {
                if (screenDistance < Constants.ParamDeadzone)
                    return true;

                _brushParamDeadzoneExceeded = true;
            }

            bool settingsChanged = false;

            if (KeyboardState.ModifierKeys.HasFlag(Keys.Shift))
            {
                if (KeyboardState.ModifierKeys.HasFlag(Keys.Control))
                {
                    // Ctrl+Shift: density scales with distance from pin point.
                    var density = (screenDistance / ClientSize.Height) * Constants.MaxDensity;

                    SetBrush(UiStateSettings.ObjectBrushDensity, Math.Min(Constants.MaxDensity,
                        Math.Max(Constants.MinDensity, density)));

                    settingsChanged = true;
                }
                else
                {
                    // Shift alone: radius = distance from pinned center to current cursor position.
                    float distance = Vector2.Distance(new Vector2(cursorWorldPos.X, cursorWorldPos.Z),
                        new Vector2(_brushParamPinPoint.Value.X, _brushParamPinPoint.Value.Z));

                    SetBrush(UiStateSettings.ObjectBrushRadius, Math.Min(Constants.MaxRadius * Level.SectorSizeUnit,
                        Math.Max(Constants.MinRadius * Level.SectorSizeUnit, distance)));

                    settingsChanged = true;
                }
            }

            // Alt: rotation = smoothed angle from pin point to current cursor position.
            if (KeyboardState.ModifierKeys.HasFlag(Keys.Alt))
            {
                _lastBrushWorldPosition = _brushParamPinPoint;
                UpdateMouseDirectionAngle(cursorWorldPos);

                if (_lastBrushDirectionAngle.HasValue)
                {
                    SetBrush(UiStateSettings.ObjectBrushRotation, _lastBrushDirectionAngle.Value);
                    settingsChanged = true;
                }
            }

            if (settingsChanged)
                _settingsAnnouncer.AnnounceObjectBrush();

            return settingsChanged;
        }

        #endregion

        // Keeps a value of the object brush in the settings and gives it back.
        private float SetBrush(SettingDescriptor<float> descriptor, float value)
        {
            _ = _settings.SetAsync(descriptor, value);

            return value;
        }

        #region Rendering Helpers

        private (int Shape, Vector4 Center, Vector4 Color, float Rotation)? BuildBrushOverlay()
        {
            var tool = _modes.Tool.Tool;

            if (_modes.Mode != EditorMode.ObjectPlacement || tool == EditorToolType.Selection ||
                _viewport.CameraPreview != CameraPreviewType.None || _brushCursorPosition is not { } cursor || _brushCursorRoom is null)
                return null;

            var brush = View.Brush;
            bool selecting = tool is EditorToolType.ObjectSelection or EditorToolType.ObjectDeselection;
            float density = 0.25f;

            if (!selecting && tool is not (EditorToolType.Line or EditorToolType.Pencil))
                density = Math.Clamp(brush.Density / Constants.MaxDensity, 0.1f, 0.4f);

            bool fill = tool == EditorToolType.Fill;
            var shape = fill ? ObjectBrushShape.Circle : brush.Shape;
            float radius = fill ? Level.SectorSizeUnit * 0.2f : brush.Radius;
            float rotation = -1.0f;

            if (!selecting && tool != EditorToolType.Eraser)
            {
                bool follow = !fill && brush.FollowMouseDirection;

                if (follow && tool != EditorToolType.Line && _lastBrushDirectionAngle is { } angle)
                    rotation = angle;
                else if (tool == EditorToolType.Line || !brush.RandomizeRotation || follow)
                    rotation = brush.Rotation;
            }

            return ((int)shape + 1, new Vector4(cursor, radius), new Vector4(Vector3.One, density), rotation);
        }

        #endregion
    }
}
