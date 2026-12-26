#nullable enable

using TombEditor.Viewport;

namespace TombEditor.Commands;

/// <summary>The camera of the 3D view for the key gate (<see cref="TombEditorKeyGate"/>).</summary>
/// <param name="viewport">What the 3D view shows.</param>
/// <param name="camera">The requests to the camera.</param>
internal sealed class KeyGateCamera(IViewportService viewport, ICameraRequests camera) : IKeyGateCamera
{
    /// <inheritdoc/>
    public bool FlyMode => viewport.FlyMode;

    /// <inheritdoc/>
    public bool IsPreviewing => viewport.CameraPreview != CameraPreviewType.None;

    /// <inheritdoc/>
    public void EndPreview()
        => camera.ToggleCameraPreview(false);
}
