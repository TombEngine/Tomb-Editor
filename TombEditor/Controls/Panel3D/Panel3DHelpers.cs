#nullable enable

using System;
using System.Numerics;
using TombLib;
using TombLib.LevelData;

namespace TombEditor.Controls.Panel3D
{
    public partial class Panel3D
    {
        private static int GetFloorHeight(Room room, Vector3 position)
        {
            int xSector = (int)Math.Max(0, Math.Min(room.NumXSectors - 1, Math.Floor(position.X / Level.SectorSizeUnit)));
            int zSector = (int)Math.Max(0, Math.Min(room.NumZSectors - 1, Math.Floor(position.Z / Level.SectorSizeUnit)));

            // Get the base floor height
            return room.Sectors[xSector, zSector].Floor.Min;
        }

        /// <summary>Uses the sampled frame during preview and the selected camera during editing.</summary>
        internal (Vector4 CenterRange, Vector4 DirectionDistance, Vector4 ColorStrength)? BuildDofOverlay()
        {
            if (!_editor.Level.IsTombEngine)
                return null;

            if (_editor.CameraPreviewMode != CameraPreviewType.None)
            {
                if (_flybyPreview is null)
                    return null;

                var frame = _flybyPreview.StaticFrame ?? _flybyPreview.LastFrame;

                if (frame.DofMode == DofMode.None)
                    return null;

                var rotation = Matrix4x4.CreateFromYawPitchRoll(frame.RotationY, frame.RotationX, 0.0f);
                var direction = MathC.HomogenousTransform(Vector3.UnitZ, rotation);
                return CreateDofOverlay(frame.Position, direction, frame.DofDistance, frame.DofRange, frame.DofStrength, frame.DofMode);
            }

            if (_editor.SelectedObject is not FlybyCameraInstance flyby || flyby.Room is null || flyby.DofMode == DofMode.None)
                return null;

            return CreateDofOverlay(flyby.WorldPosition, flyby.GetDirection(), flyby.DofDistance, flyby.DofRange, flyby.DofStrength, flyby.DofMode);
        }

        private static (Vector4 CenterRange, Vector4 DirectionDistance, Vector4 ColorStrength)? CreateDofOverlay(
            Vector3 origin, Vector3 direction, float distance, float range, float strength, DofMode mode)
        {
            float clampedStrength = Math.Clamp(strength, 0.0f, 1.0f);

            if (!(clampedStrength > 0.0f))
                return null;

            float directionLengthSquared = direction.LengthSquared();

            if (!float.IsFinite(directionLengthSquared) || directionLengthSquared <= MathC.Epsilon)
                return null;

            float multiplier = 0.35f - clampedStrength * 0.15f;
            return (new Vector4(origin, Math.Max(range, 1.0f)),
                new Vector4(Vector3.Normalize(direction), Math.Max(distance, 0.0f)),
                new Vector4(multiplier, multiplier, multiplier, (float)mode));
        }

        protected override bool Antialias => _editor.Configuration.Rendering3D_Antialias;

        protected override Vector4 ClearColor =>
            _editor.SelectedRoom?.AlternateBaseRoom is not null ?
                _editor.Configuration.UI_ColorScheme.ColorFlipRoom :
                ShowHorizon ? new Vector4(0) : _editor.Configuration.UI_ColorScheme.Color3DBackground;
    }
}
