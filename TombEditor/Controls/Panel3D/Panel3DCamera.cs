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
    internal partial class Panel3D
    {
        public void ResetCamera(bool forceNewCamera = false, Room? destRoom = null)
        {
            ExitFlyMode(centerCursor: false);
            var room = destRoom ?? _selection.Value.Room;

            // Point the camera to the room's center, from a distance that fits the room.
            ViewFocus focus = room is null ? new ViewFocus(Vector3.Zero, ViewFocus.DistanceFor(0, 0)) : ViewFocus.OfRoom(room);
            var target = focus.Target;
            var dist = focus.Distance;
            var rotX = 0.6f;
            var rotY = (float)Math.PI;

            bool flybyPreviewActive = _flybyPreview is not null && _flybyPreview.SavedCamera is not null;

            if (flybyPreviewActive || Camera is null || forceNewCamera || !_settings.Get(ViewportSettings.AnimateCameraOnReset))
            {
                var newCamera = new ArcBallCamera(target, rotX, rotY, -(float)Math.PI / 2, (float)Math.PI / 2, dist, MinCameraDistance, MaxCameraDistance, _settings.Get(ViewportSettings.FieldOfView) * (float)(Math.PI / 180));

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
        /// Points the camera at the middle of a sector of the selected room, with the animation of camera relocations when the user turned it on.
        /// </summary>
        /// <param name="sector">The sector, in the coordinates of the selected room.</param>
        /// <param name="height">The height to look at, relative to the room, or <see langword="null"/> for the middle of the room.</param>
        public void MoveCameraToSector(VectorInt2 sector, float? height = null)
        {
            if (_selection.Value.Room is not { } room)
                return;

            var nextPos = new Vector3(sector.X * Level.SectorSizeUnit + Level.HalfSectorSizeUnit, height ?? room.GetLocalCenter().Y, sector.Y * Level.SectorSizeUnit + Level.HalfSectorSizeUnit) + room.WorldPos;

            MoveCameraTo(nextPos);
        }

        private void MoveCameraTo(Vector3 nextPos)
        {
            if (_settings.Get(ViewportSettings.AnimateCameraOnRelocation))
            {
                AnimateCamera(nextPos);
            }
            else
            {
                // Otherwise the view would glide on to where it was going, such as to the room of a reset.
                if (_movementTimer.Animating)
                    _movementTimer.Stop(force: true);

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
