using TombLib.LevelData;

namespace TombEditor.Viewport;

/// <summary>
/// Sent on the messenger of the program after the camera of the 3D view was asked to frame a room (<see cref="ICameraRequests.ResetCamera"/> of <see cref="CameraRequests"/>), once
/// the attached view, if any, did it.
/// </summary>
/// <param name="NewCamera">Whether the view jumped with a new camera at the default angles.</param>
/// <param name="Room">The room that was framed, or <see langword="null"/> for the selected room.</param>
public sealed record CameraResetMessage(bool NewCamera, Room? Room);
