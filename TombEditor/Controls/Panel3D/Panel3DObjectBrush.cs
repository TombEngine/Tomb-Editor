#nullable enable

using Keys = TombLib.Input.EditorKey;
using System;
using System.Drawing;
using System.Numerics;
using TombEditor.Controls.Panel3D.Gestures;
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
        // The direction of the brush, which a stroke follows and the wheel and the keys turn between strokes.
        private readonly BrushDirection _brushDirection = new();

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

            Vector3 position = GetWorldPositionFromRay(ray, picking.Distance);

            return (picking.IsFloorHorizontalPlane ? position : BrushFloor.GoOntoStep(picking.Room, position, ray.Direction), picking.Room);
        }

        #endregion

        #region Brush Cursor State

        // Update brush cursor position for rendering overlay.
        private void SetBrushCursor(Vector3 worldPos, Room room)
        {
            float? floorH = BrushFloor.GetHeight(room, new Vector2(worldPos.X - room.WorldPos.X, worldPos.Z - room.WorldPos.Z));
            float y = floorH.HasValue ? (floorH.Value + room.WorldPos.Y) : room.WorldPos.Y;

            _brushCursorPosition = new Vector3(worldPos.X, y, worldPos.Z);
            _brushCursorRoom = room;
        }

        #endregion

        #region Mouse Handlers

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
                _brushDirection.Angle = SetBrush(UiStateSettings.ObjectBrushRotation,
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

            if (_modes.Tool.Tool == EditorToolType.Fill)
                _edits.BrushFill.Fill(_selection.Value.Room!, _brushDirection);
            else
                BeginGesture(new ObjectBrushGesture(_selection, _modes, _edits, _brushDirection, MoveBrushCursor, Invalidate, floorHit.Value.WorldPos));

            Invalidate();
        }

        // The brush goes along with the pointer in the object placement mode, whatever else a button does there.
        private bool MoveBrush(Point location)
            => _gesture is ObjectBrushGesture stroke ? stroke.Move(location) : HoverBrush(location);

        // Returns true if the brush consumed the mouse move event (redraw needed).
        private bool HoverBrush(Point location)
        {
            if (_modes.Mode != EditorMode.ObjectPlacement || _modes.Tool.Tool == EditorToolType.Selection)
                return false;

            if (PickBrushFloorPosition(location) is not { } hit)
                return false;

            if (UpdateBrushParameters(location, hit.WorldPos))
                return true;

            SetBrushCursor(hit.WorldPos, hit.Room);
            Invalidate();

            return true;
        }

        private Vector3? MoveBrushCursor(Point location)
        {
            if (PickBrushFloorPosition(location) is not { } hit)
                return null;

            SetBrushCursor(hit.WorldPos, hit.Room);

            return hit.WorldPos;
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
                _brushDirection.Follow(_brushParamPinPoint.Value, cursorWorldPos);

                if (_brushDirection.Angle is { } rotation)
                {
                    SetBrush(UiStateSettings.ObjectBrushRotation, rotation);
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

        internal (int Shape, Vector4 Center, Vector4 Color, float Rotation)? BuildBrushOverlay()
        {
            if (_modes.Tool.ExtensionTool is { } extensionTool)
                return BuildToolBrushOverlay(extensionTool);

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

                if (follow && tool != EditorToolType.Line && _brushDirection.Angle is { } angle)
                    rotation = angle;
                else if (tool == EditorToolType.Line || !brush.RandomizeRotation || follow)
                    rotation = brush.Rotation;
            }

            return ((int)shape + 1, new Vector4(cursor, radius), new Vector4(Vector3.One, density), rotation);
        }

        #endregion
    }
}
