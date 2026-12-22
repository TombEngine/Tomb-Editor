#nullable enable

using TombLib;
using TombLib.LevelData;

namespace TombEditor.Services;

/// <summary>
/// The camera of the editor as the key gate reads it: the fly mode, the camera preview and the moves of the camera. The state is <see cref="Viewport.IViewportService"/> and the
/// moves are <see cref="Viewport.ICameraRequests"/>; the editor forwards to them, and raises the legacy events of the requests. The mode, the tool and the action are
/// <see cref="Modes.IModeService"/>.
/// </summary>
public interface IEditorMode
{
    /// <summary>Gets a value that tells whether the camera of the 3D view flies.</summary>
    bool FlyMode { get; }

    /// <summary>Gets what the camera preview shows.</summary>
    CameraPreviewType CameraPreviewMode { get; }

    /// <summary>Turns the fly mode of the camera on or off.</summary>
    /// <param name="state"><see langword="true"/> to turn it on.</param>
    void ToggleFlyMode(bool state);

    /// <summary>Turns the preview of a camera on or off.</summary>
    /// <param name="state"><see langword="true"/> to turn it on.</param>
    /// <param name="obj">The object whose view the preview shows, or <see langword="null"/>.</param>
    void ToggleCameraPreview(bool state, PositionBasedObjectInstance? obj = null);

    /// <summary>Moves the camera to the selected room.</summary>
    /// <param name="newCamera">Whether a new camera is made.</param>
    /// <param name="room">The room to show, or <see langword="null"/> for the selected one.</param>
    void ResetCamera(bool newCamera = false, Room? room = null);

    /// <summary>Moves the camera to a sector of the selected room.</summary>
    /// <param name="sector">The sector.</param>
    void MoveCameraToSector(VectorInt2 sector);
}
