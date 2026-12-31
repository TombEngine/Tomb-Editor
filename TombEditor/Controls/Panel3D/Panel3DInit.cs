#nullable enable

using System.Numerics;
using TombEditor.Rendering;
using TombEditor.Settings;
using TombLib.Graphics;
using TombLib.WPF.Controls.Rendering;

namespace TombEditor.Controls.Panel3D;

internal partial class Panel3D
{
    /// <summary>Attaches the level viewport to the graphics queue shared by the WPF previews.</summary>
    public void InitializeRendering()
    {
        _levelRenderer?.Dispose();
        _levelRenderer = null;
        _gizmo = null;

        var device = SharedGraphicsDevice;
        var renderer = new LevelRenderer(device, _wadGeometry, _settings.Get(ViewportSettings.SafeMode));

        try
        {
            _levelRenderer = renderer;
            CreateGizmo();
            InitializeSurface(device, DrawLevel);
            ResetCamera(true);
        }
        catch
        {
            _gizmo = null;
            renderer.Dispose();
            _levelRenderer = null;
            throw;
        }
    }

    private void CreateGizmo()
    {
        _gizmo = _createGizmo(() => View);

        // The view as it was drawn last, which is also the one that the pointer picks in.
        _gizmo.Viewer = () => new GizmoView(_viewProjection, _displayedCameraPosition, new Vector2(_displayedSize.Width, _displayedSize.Height), RenderingDpi.GetScale(this));
    }
}
