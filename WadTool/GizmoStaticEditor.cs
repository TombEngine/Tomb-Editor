#nullable enable

using System.Numerics;
using TombLib.Graphics;
using TombLib.Wad.ModelEditing;
using WadTool.Controls;

namespace WadTool
{
    public class GizmoStaticEditor : BaseGizmo
    {
        internal const float MaximumScale = 128.0f;
        internal const float MinimumScale = 1.0f / MaximumScale;

        private readonly Configuration _configuration;
        private readonly PanelRenderingStaticEditor _control;

        internal GizmoStaticEditor(PanelRenderingStaticEditor control)
        {
            _configuration = control.Configuration;
            _control = control;
        }

        protected override void GizmoMove(Vector3 newPos) => _control.StaticPosition = newPos;
        protected override void GizmoMoveDelta(Vector3 delta) { }
        protected override void GizmoRotateX(float newAngle) => _control.StaticRotation = new Vector3(newAngle, _control.StaticRotation.Y, _control.StaticRotation.Z);
        protected override void GizmoRotateY(float newAngle) => _control.StaticRotation = new Vector3(_control.StaticRotation.X, newAngle, _control.StaticRotation.Z);
        protected override void GizmoRotateZ(float newAngle) => _control.StaticRotation = new Vector3(_control.StaticRotation.X, _control.StaticRotation.Y, newAngle);
        protected override void GizmoScaleX(float newScale) => SetScale(0, newScale);
        protected override void GizmoScaleY(float newScale) => SetScale(1, newScale);
        protected override void GizmoScaleZ(float newScale) => SetScale(2, newScale);

        private void SetScale(int axis, float scale)
            => _control.StaticScale = ScaleFactors.With(_control.StaticScale, axis, scale, _control.KeepProportions, MinimumScale, MaximumScale);

        protected override Vector3 Position => _control != null ? _control.StaticPosition : Vector3.Zero;
        protected override float RotationY => _control.StaticRotation.Y;
        protected override float RotationX => _control.StaticRotation.X;
        protected override float RotationZ => _control.StaticRotation.Z;
        protected override Vector3 Scale => _control.StaticScale;

        protected override float CenterCubeSize => _control.GizmoScale * _configuration.GizmoStatic_CenterCubeSize;
        protected override float TranslationConeSize => _control.GizmoScale * _configuration.GizmoStatic_TranslationConeSize;
        protected override float Size => _control.GizmoScale * _configuration.GizmoStatic_Size;
        protected override float ScaleCubeSize => _control.GizmoScale * _configuration.GizmoStatic_ScaleCubeSize;
        protected override float LineThickness => _control.GizmoScale * _configuration.GizmoStatic_LineThickness;

        // The factors belong to the axes of the mesh, so each handle stands along the one that it changes.
        protected override Quaternion TargetRotation => Quaternion.CreateFromYawPitchRoll(RotationY, RotationX, RotationZ);
        protected override bool ScaleFollowsTarget => true;
        protected override bool ArrowsFollowTarget => _configuration.Gizmo_ArrowsFollowObject;

        protected override GizmoOrientation Orientation => GizmoOrientation.Normal;

        protected override bool SupportScale => true;
        protected override bool SupportTranslateX => true;
        protected override bool SupportTranslateY => true;
        protected override bool SupportTranslateZ => true;
        protected override bool SupportRotationY => true;
        protected override bool SupportRotationX => true;
        protected override bool SupportRotationZ => true;
    }
}
