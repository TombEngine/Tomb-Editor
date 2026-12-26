#nullable enable

using Keys = TombLib.Input.EditorKey;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Numerics;
using System.Runtime.InteropServices;
using TombEditor.Features.FlybyTimeline.Preview;
using TombEditor.FlybyCameras;
using TombEditor.Notifications;
using TombEditor.Rooms;
using TombLib;
using TombLib.Graphics;
using TombLib.Input;
using TombLib.LevelData;
using TombLib.Utils;
using TombLib.Wad;
using TombLib.WPF.Controls.Rendering;
using TombLib.WPF.Input;

namespace TombEditor.Controls.Panel3D
{
    internal partial class Panel3D
    {
        [DllImport("user32.dll")]
        private static extern short GetAsyncKeyState(int virtualKey);

        private static bool IsKeyPressed(Keys key) => GetAsyncKeyState((int)key) < 0;

        private void MoveTimer_Tick(object sender, EventArgs e)
        {
            if (_movementTimer.Animating)
            {
                if (_movementTimer.Mode == AnimationMode.Snap)
                {
                    var lerpedRot = Vector2.Lerp(_lastCameraRot, _nextCameraRot, _movementTimer.MoveMultiplier);
                    Camera.Target = Vector3.Lerp(_lastCameraPos, _nextCameraPos, _movementTimer.MoveMultiplier);
                    Camera.RotationX = lerpedRot.X;
                    Camera.RotationY = lerpedRot.Y;
                    Camera.Distance = (float)MathC.Lerp(_lastCameraDist, _nextCameraDist, _movementTimer.MoveMultiplier);
                }
                Invalidate();
            }
            else
            {
                switch (_movementTimer.MoveKey)
                {
                    case Keys.Up:
                        Camera.Rotate(0, -View.NavigationSpeedKeyRotate * _movementTimer.MoveMultiplier);
                        Invalidate();
                        break;

                    case Keys.Down:
                        Camera.Rotate(0, View.NavigationSpeedKeyRotate * _movementTimer.MoveMultiplier);
                        Invalidate();
                        break;

                    case Keys.Left:
                        Camera.Rotate(View.NavigationSpeedKeyRotate * _movementTimer.MoveMultiplier, 0);
                        Invalidate();
                        break;

                    case Keys.Right:
                        Camera.Rotate(-View.NavigationSpeedKeyRotate * _movementTimer.MoveMultiplier, 0);
                        Invalidate();
                        break;

                    case Keys.PageUp:
                        Camera.Zoom(-View.NavigationSpeedKeyZoom * _movementTimer.MoveMultiplier);
                        Invalidate();
                        break;

                    case Keys.PageDown:
                        Camera.Zoom(View.NavigationSpeedKeyZoom * _movementTimer.MoveMultiplier);
                        Invalidate();
                        break;
                }
            }
        }

        protected override void OnCaptureInterrupted() => ExitFlyMode(centerCursor: false);

        private void FlyModeTimer_Tick(object sender, EventArgs e)
        {
            bool active = _lastWindow == GetForegroundWindow();

            if (!active || IsKeyPressed(Keys.Escape))
            {
                ExitFlyMode(centerCursor: active);
                return;
            }

            Capture = true;

            Invalidate();
            var elapsed = _flightClock.Elapsed;
            _flightClock.Restart();
            Camera.MoveCameraPlane(ViewportMotion.FlightDelta(elapsed, View.FlyModeMoveSpeed,
                ModifierKeys, IsKeyPressed));

            var room = RoomAtPosition.Find(_document.Value.Level, Camera.GetPosition(), _selection.Value.Room);

            if (room != null)
                SelectRoom(room);

            /* Camera rotation handling */
            var cursorPos = PointToClient(PointerState.ScreenPosition);

            var delta = WarpMouseCursor(cursorPos, _lastMousePosition);
            float rotationSpeed = View.NavigationSpeedMouseRotate;
            Camera.Rotate(delta.X * rotationSpeed, -delta.Y * rotationSpeed);

            if (CanUseGizmo())
                _gizmo.MouseMoved(_viewProjection, GetRay(cursorPos.X, cursorPos.Y));

            _lastMousePosition = cursorPos;
        }

        public void ToggleFlyMode(bool state)
        {
            if (!state)
            {
                ExitFlyMode(centerCursor: true);
                return;
            }

            if (_oldCamera is not null || _viewport.CameraPreview != CameraPreviewType.None)
                return;

            StopOrbitInteraction();
            _lastWindow = GetForegroundWindow();
            _oldCamera = Camera;
            Camera = new FreeCamera(_oldCamera.GetPosition(), _oldCamera.RotationX, _oldCamera.RotationY - MathF.PI,
                _oldCamera.MinRotationX, _oldCamera.MaxRotationX, _oldCamera.FieldOfView);

            _lastMousePosition = PointToClient(PointerState.ScreenPosition);
            PointerState.Hide();
            _viewport.SetFlyMode(true);
            _flightClock.Restart();
            _flyModeTimer.Start();
        }

        private void ExitFlyMode(bool centerCursor)
        {
            if (_oldCamera is not { } orbit)
                return;

            _oldCamera = null;
            _flyModeTimer.Stop();
            _flightClock.Reset();
            _viewport.SetFlyMode(false);
            Capture = false;
            PointerState.Show();

            var position = Camera.GetPosition();
            orbit.RotationX = Camera.RotationX;
            orbit.RotationY = Camera.RotationY - MathF.PI;
            orbit.Distance = Level.SectorSizeUnit;
            orbit.Position = position;
            orbit.Target = position + Camera.GetDirection() * Level.SectorSizeUnit;
            Camera = orbit;
            _pointerTrail.EndFlight();
            Invalidate();

            if (centerCursor)
            {
                var size = ClientSize;
                PointerState.ScreenPosition = PointToScreen(new Point(size.Width / 2, size.Height / 2));
            }
        }

        private void StopOrbitInteraction()
        {
            _movementTimer.Stop(force: true);
            CancelPointer();
        }

        public void ToggleCameraPreview(bool state, PositionBasedObjectInstance? obj = null)
        {
            if (!state)
            {
                ExitCameraPreview();
                return;
            }

            // Don't start if fly mode is active.
            if (_viewport.FlyMode)
                return;

            // Flyby sequence playback is handled by FlybyTimelineViewModel so the timeline and playhead stay synchronized.
            if (obj is FlybyCameraInstance)
                return;

            // Restart cleanly when switching between preview targets or modes.
            if (_viewport.CameraPreview != CameraPreviewType.None || _flybyPreview != null)
                ExitCameraPreview(false);

            StopOrbitInteraction();

            // Save the current camera before swapping to a free camera for preview.
            var savedCamera = Camera;
            Camera = new FreeCamera(savedCamera.GetPosition(),
                savedCamera.RotationX, savedCamera.RotationY - (float)Math.PI, -(float)Math.PI / 2, (float)Math.PI / 2,
                savedCamera.FieldOfView);

            if (obj is not CameraInstance cam)
            {
                // No specific object - enter static preview mode for external control (e.g. the flyby camera window).
                EnterStaticPreview(new FlybyPreview(savedCamera), "Camera preview active. Change parameters to update.");
                return;
            }

            // Static camera preview: position the camera at the instance's world position
            // and orient it towards the trigger-defined target or Lara.
            var preview = new FlybyPreview(savedCamera);
            Camera.Position = cam.WorldPosition;

            var targetPos = ResolveCameraTarget(cam);
            var toTarget = targetPos - Camera.Position;
            float distSq = toTarget.LengthSquared();

            // Fall back to +Z if target coincides with camera position.
            var direction = distSq > 0.001f ? toTarget / (float)Math.Sqrt(distSq) : Vector3.UnitZ;

            Camera.RotationY = (float)Math.Atan2(direction.X, direction.Z);
            Camera.RotationX = (float)Math.Asin(-direction.Y);

            EnterStaticPreview(preview, "Camera preview active. Press ESC or click to exit.");
        }

        public void ShowPreviewFrame(FlybyCameraInstance camera)
        {
            if (_viewport.CameraPreview == CameraPreviewType.Static)
                ShowPreviewFrame(FlybyPreview.GetFrameForCamera(camera));
        }

        public void ShowPreviewFrame(FlybyFrameState frame)
        {
            if (_viewport.CameraPreview != CameraPreviewType.Static || _flybyPreview is null)
                return;

            _flybyPreview.SetStaticFrame(Camera, frame);
            Invalidate();
        }

        private void EnterStaticPreview(FlybyPreview preview, string message)
        {
            _flybyPreview = preview;

            _viewport.SetCameraPreview(CameraPreviewType.Static);
            _notifications.NotifyOrClear(message, PopupType.Info);

            Invalidate();
        }

        private void ExitCameraPreview(bool notifyUser = true)
        {
            if (_flybyPreview != null)
            {
                Camera = _flybyPreview.SavedCamera;
                _flybyPreview.Dispose();
                _flybyPreview = null;
            }

            _viewport.SetCameraPreview(CameraPreviewType.None);

            if (notifyUser)
                _notifications.NotifyOrClear("Camera preview ended.", PopupType.Info);

            Invalidate();
        }

        /// <summary>
        /// Resolves the look-at target for a static camera preview.
        /// Prioritizes the camera's room and its neighbors before searching remaining rooms.
        /// Falls back to Lara's position if no CAMERA_TARGET trigger is found.
        /// </summary>
        private Vector3 ResolveCameraTarget(CameraInstance cameraInstance)
        {
            var level = _document.Value.Level;
            var cameraRoom = cameraInstance.Room;

            // Build prioritized search order: camera's room and neighbors first, then remaining rooms
            var searchedRooms = new HashSet<Room>();
            var prioritizedRooms = new List<Room>();

            if (cameraRoom is not null)
            {
                foreach (var room in cameraRoom.AndAdjoiningRooms)
                {
                    if (searchedRooms.Add(room))
                        prioritizedRooms.Add(room);
                }
            }

            foreach (var room in level.ExistingRooms)
            {
                if (searchedRooms.Add(room))
                    prioritizedRooms.Add(room);
            }

            // Search for a Camera trigger referencing this instance and a co-located Target trigger
            foreach (var room in prioritizedRooms)
            {
                var target = FindCameraTargetInRoom(room, cameraInstance);

                if (target is not null)
                    return target.Value;
            }

            // No CAMERA_TARGET found - fall back to Lara's position
            var lara = level.ExistingRooms
                .SelectMany(r => r.Objects)
                .OfType<MoveableInstance>()
                .FirstOrDefault(m => m.WadObjectId == WadMoveableId.Lara);

            if (lara is not null)
                return lara.WorldPosition;

            // Last resort: look straight ahead from the camera position
            return cameraInstance.WorldPosition + (Vector3.UnitZ * Level.SectorSizeUnit);
        }

        private Vector3? FindCameraTargetInRoom(Room room, CameraInstance cameraInstance)
        {
            int xCount = room.Sectors.GetLength(0);
            int zCount = room.Sectors.GetLength(1);

            for (int x = 0; x < xCount; x++)
            {
                for (int z = 0; z < zCount; z++)
                {
                    var triggers = room.Sectors[x, z].Triggers;

                    bool hasCameraTrigger = triggers.Any(t =>
                        t.TargetType == TriggerTargetType.Camera && t.Target == cameraInstance);

                    if (!hasCameraTrigger)
                        continue;

                    // Found a Camera trigger - check for a Target trigger on the same sector
                    var targetInstance = triggers
                        .Where(t => t.TargetType == TriggerTargetType.Target && t.Target is PositionBasedObjectInstance)
                        .Select(t => t.Target as PositionBasedObjectInstance)
                        .FirstOrDefault();

                    if (targetInstance is not null)
                        return targetInstance.WorldPosition;
                }
            }

            return null;
        }
    }
}
