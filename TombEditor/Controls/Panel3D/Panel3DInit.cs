#nullable enable

using TombEditor.Rendering;
using TombEditor.Settings;

namespace TombEditor.Controls.Panel3D;

public partial class Panel3D
{
    /// <summary>Attaches the level viewport to the graphics queue shared by the WPF previews.</summary>
    public void InitializeRendering()
    {
        _levelRenderer?.Dispose();
        _levelRenderer = null;
        _gizmo = null;

        var device = SharedGraphicsDevice;
        var renderer = new LevelRenderer(device, _wadGeometry, _editor.Settings.Get(ViewportSettings.SafeMode));

        try
        {
            _levelRenderer = renderer;
            _gizmo = new Gizmo(_editor, () => View);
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
}
