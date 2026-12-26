#nullable enable

using System.Numerics;
using TombLib.Graphics;
using WadTool.Controls;

namespace WadTool
{
    public class GizmoStaticEditorLight : BaseGizmo
    {
        private readonly Configuration _configuration;
        private readonly PanelRenderingStaticEditor _control;

        internal GizmoStaticEditorLight(PanelRenderingStaticEditor control)
        {
            _configuration = control.Configuration;
            _control = control;
        }

        protected override void GizmoMove(Vector3 newPos)
        {
            if (_control.SelectedLight is not { } light)
                return;

            light.Position = newPos;
            _control.UpdateLights();
        }
        protected override void GizmoMoveDelta(Vector3 delta) { }
        protected override void GizmoRotateX(float newAngle) { }
        protected override void GizmoRotateY(float newAngle) { }
        protected override void GizmoRotateZ(float newAngle) { }
        protected override void GizmoScaleX(float newScale)
        {
            // Set some limits to scale
            if (newScale < 1.0f)
                newScale = 1.0f;
            if (newScale > 128.0f)
                newScale = 128.0f;

            if (_control.SelectedLight is not { } light)
                return;

            light.Radius = newScale;
            _control.UpdateLights();
        }
        protected override void GizmoScaleY(float newScale) => GizmoScaleX(newScale);
        protected override void GizmoScaleZ(float newScale) => GizmoScaleX(newScale);

        protected override Vector3 Position => _control.SelectedLight is not null ? _control.SelectedLight.Position : Vector3.Zero;
        protected override float RotationY => 0;
        protected override float RotationX => 0;
        protected override float RotationZ => 0;
        protected override Vector3 Scale => _control.SelectedLight is not null ? new Vector3(_control.SelectedLight.Radius) : Vector3.Zero;

        protected override float CenterCubeSize => _control.GizmoScale * _configuration.GizmoStatic_CenterCubeSize;
        protected override float TranslationConeSize => _control.GizmoScale * _configuration.GizmoStatic_TranslationConeSize;
        protected override float Size => _control.GizmoScale * _configuration.GizmoStatic_Size;
        protected override float ScaleCubeSize => _control.GizmoScale * _configuration.GizmoStatic_ScaleCubeSize;
        protected override float LineThickness => _control.GizmoScale * _configuration.GizmoStatic_LineThickness;

        protected override GizmoOrientation Orientation => GizmoOrientation.Normal;

        protected override bool SupportScale => true;
        protected override bool SupportTranslateX => true;
        protected override bool SupportTranslateY => true;
        protected override bool SupportTranslateZ => true;
        protected override bool SupportRotationY => false;
        protected override bool SupportRotationX => false;
        protected override bool SupportRotationZ => false;


    }
}
