#nullable enable

using TombLib;
using TombLib.LevelData;

namespace TombEditor.Services;

/// <summary>
/// The mode and the tool of the editor, the action that is under way, and the camera: the state that the mode switches and the camera commands change.
/// </summary>
public interface IEditorMode
{
    /// <summary>Gets or sets the mode of the editor.</summary>
    EditorMode Mode { get; set; }

    /// <summary>Gets or sets the tool of the editor.</summary>
    EditorTool Tool { get; set; }

    /// <summary>Gets or sets the action that the user is performing, or <see langword="null"/> for none.</summary>
    IEditorAction? Action { get; set; }

    /// <summary>Gets or sets a value that tells whether the camera of the 3D view flies.</summary>
    bool FlyMode { get; set; }

    /// <summary>Gets or sets what the camera preview shows.</summary>
    CameraPreviewType CameraPreviewMode { get; set; }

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
