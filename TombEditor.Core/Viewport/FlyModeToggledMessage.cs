namespace TombEditor.Viewport;

/// <summary>
/// Sent on the messenger of the program after the 3D view was asked to let its camera fly or to end the flight (<see cref="ICameraRequests.ToggleFlyMode"/> of
/// <see cref="CameraRequests"/>), once the attached view, if any, did it. Whether the camera flies then is <see cref="IViewportService.FlyMode"/>, which has a message of its own
/// (<see cref="FlyModeChangedMessage"/>): a flight also ends without a request.
/// </summary>
/// <param name="On">Whether a flight was asked for; <see langword="false"/> for its end.</param>
public sealed record FlyModeToggledMessage(bool On);
