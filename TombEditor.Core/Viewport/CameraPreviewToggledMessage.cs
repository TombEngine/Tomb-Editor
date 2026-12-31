using TombLib.LevelData;

namespace TombEditor.Viewport;

/// <summary>
/// Sent on the messenger of the program after the 3D view was asked to start or to end the preview of a camera (<see cref="ICameraRequests.ToggleCameraPreview"/> of
/// <see cref="CameraRequests"/>), once the attached view, if any, did it. The flyby timeline plays the sequence of a flyby camera when it hears it. What the view shows then is
/// <see cref="IViewportService.CameraPreview"/>.
/// </summary>
/// <param name="On">Whether a preview was asked for; <see langword="false"/> for its end.</param>
/// <param name="Camera">The camera whose view was asked for, or <see langword="null"/> for a preview that its caller feeds frame by frame.</param>
public sealed record CameraPreviewToggledMessage(bool On, PositionBasedObjectInstance? Camera);
