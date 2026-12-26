#nullable enable

using TombEditor.Services;
using TombEditor.Viewport;
using TombLib;
using TombLib.LevelData;

namespace TombEditor.Commands;

/// <summary>The camera of the 3D view as the key gate reads and moves it (<see cref="TombEditorKeyGate"/>).</summary>
/// <param name="viewport">What the 3D view shows.</param>
/// <param name="camera">The requests to the camera.</param>
internal sealed class KeyGateCamera(IViewportService viewport, ICameraRequests camera) : IEditorMode
{
    /// <inheritdoc/>
    public bool FlyMode => viewport.FlyMode;

    /// <inheritdoc/>
    public CameraPreviewType CameraPreviewMode => viewport.CameraPreview;

    /// <inheritdoc/>
    public void ToggleFlyMode(bool state)
        => camera.ToggleFlyMode(state);

    /// <inheritdoc/>
    public void ToggleCameraPreview(bool state, PositionBasedObjectInstance? obj = null)
        => camera.ToggleCameraPreview(state, obj);

    /// <inheritdoc/>
    public void ResetCamera(bool newCamera = false, Room? room = null)
        => camera.ResetCamera(newCamera, room);

    /// <inheritdoc/>
    public void MoveCameraToSector(VectorInt2 sector)
        => camera.MoveCameraToSector(sector);
}
