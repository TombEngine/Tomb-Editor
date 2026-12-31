namespace TombEditor.Viewport;

/// <summary>
/// Sent on the messenger of the program after the 3D view started or ended the preview of a camera (<see cref="IViewportService.SetCameraPreview"/>).
/// </summary>
/// <param name="Previous">The preview before the change.</param>
/// <param name="Current">The preview now.</param>
public sealed record CameraPreviewChangedMessage(CameraPreviewType Previous, CameraPreviewType Current);
