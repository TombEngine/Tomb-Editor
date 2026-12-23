#nullable enable

using System;
using System.Drawing;
using System.Numerics;
using TombEditor.Navigation;
using TombEditor.Settings;
using TombEditor.Viewport;
using TombLib;
using TombLib.Graphics;
using TombLib.LevelData;
using TombLib.WPF.Controls.Rendering;

namespace TombEditor.Controls.Panel3D
{
    public partial class Panel3D
    {
        public void ResetCamera(bool forceNewCamera = false, Room? destRoom = null)
        {
            if (_editor is null)
                return;

            ExitFlyMode(centerCursor: false);
            var room = destRoom ?? _editor.SelectedRoom;

            // Point the camera to the room's center, from a distance that fits the room.
            ViewFocus focus = room is null ? new ViewFocus(Vector3.Zero, ViewFocus.DistanceFor(0, 0)) : ViewFocus.OfRoom(room);
            var target = focus.Target;
            var dist = focus.Distance;
            var rotX = 0.6f;
            var rotY = (float)Math.PI;

            bool flybyPreviewActive = _flybyPreview is not null && _flybyPreview.SavedCamera is not null;

            if (flybyPreviewActive || Camera is null || forceNewCamera || !_editor.Settings.Get(ViewportSettings.AnimateCameraOnReset))
            {
                var newCamera = new ArcBallCamera(target, rotX, rotY, -(float)Math.PI / 2, (float)Math.PI / 2, dist, 100, 1000000, _editor.Settings.Get(ViewportSettings.FieldOfView) * (float)(Math.PI / 180));

                if (flybyPreviewActive)
                    _flybyPreview!.SavedCamera = newCamera;
                else
                    Camera = newCamera;

                Invalidate();
            }
            else
            {
                AnimateCamera(target, new Vector2(rotX, rotY), dist);
            }
        }

        /// <summary>
        /// Moves the camera to a point and a distance and keeps its angles, with the animation of camera relocations when the user turned it on. A camera preview stays as it is, because the
        /// camera of the editor is not the one on the screen then.
        /// </summary>
        /// <param name="focus">Where the camera looks and from how far, in world units.</param>
        public void FocusCamera(ViewFocus focus)
        {
            if (_editor is null || Camera is null || _viewport.CameraPreview != CameraPreviewType.None)
                return;

            ExitFlyMode(centerCursor: false);

            if (_editor.Settings.Get(ViewportSettings.AnimateCameraOnRelocation))
            {
                AnimateCamera(focus.Target, new Vector2(Camera.RotationX, Camera.RotationY), focus.Distance);
            }
            else
            {
                Camera.Target = focus.Target;
                Camera.Distance = Math.Clamp(focus.Distance, Camera.MinDistance, Camera.MaxDistance);
                Invalidate();
            }
        }

        /// <summary>
        /// Points the camera at the middle of a sector of the selected room, at the height of the middle of the room, with the animation of camera relocations when the user turned
        /// it on.
        /// </summary>
        /// <param name="sector">The sector, in the coordinates of the selected room.</param>
        public void MoveCameraToSector(VectorInt2 sector)
        {
            if (_editor?.SelectedRoom is not { } room)
                return;

            Vector3 center = room.GetLocalCenter();
            var nextPos = new Vector3(sector.X * Level.SectorSizeUnit + Level.HalfSectorSizeUnit, center.Y, sector.Y * Level.SectorSizeUnit + Level.HalfSectorSizeUnit) + room.WorldPos;

            if (_editor.Settings.Get(ViewportSettings.AnimateCameraOnRelocation))
            {
                AnimateCamera(nextPos);
            }
            else
            {
                Camera.Target = nextPos;
                Invalidate();
            }
        }

        Camera? ICameraRequests.ViewCamera
            => Camera;

        public int TranslateCameraMouseMovement(Point value, bool horizontal = false)
        {
            if (Camera.RotationY < Math.PI * (1.0 / 4.0))
                return horizontal ? value.X : value.Y;
            else if (Camera.RotationY < Math.PI * (3.0 / 4.0))
                return horizontal ? value.Y : -value.X;
            else if (Camera.RotationY < Math.PI * (5.0 / 4.0))
                return horizontal ? -value.X : -value.Y;
            else if (Camera.RotationY < Math.PI * (7.0 / 4.0))
                return horizontal ? -value.Y : value.X;
            else
                return horizontal ? value.X : value.Y;
        }

        private void AnimateCamera(Vector3 oldPos, Vector3 newPos, Vector2 oldRot, Vector2 newRot, float oldDist, float newDist, float speed = 0.5f)
        {
            _nextCameraPos = newPos;
            _lastCameraPos = oldPos;
            _lastCameraRot = oldRot;
            _nextCameraRot = newRot;
            _lastCameraDist = oldDist;
            _nextCameraDist = newDist;

            _movementTimer.Animate(AnimationMode.Snap, speed);
        }

        private void AnimateCamera(Vector3 newPos, Vector2 newRot, float newDist, float speed = 0.5f)
            => AnimateCamera(Camera.Target, newPos, new Vector2(Camera.RotationX, Camera.RotationY), newRot, Camera.Distance, newDist, speed);

        private void AnimateCamera(Vector3 newPos, float speed = 0.5f)
            => AnimateCamera(newPos, new Vector2(Camera.RotationX, Camera.RotationY), Camera.Distance, speed);
    }
}
