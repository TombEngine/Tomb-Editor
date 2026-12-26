namespace TombEditor.Viewport;

/// <summary>
/// Sent on the messenger of the program after the camera of the 3D view started or stopped flying (<see cref="IViewportService.SetFlyMode"/>).
/// </summary>
/// <param name="Previous">Whether it flew before the change.</param>
/// <param name="Current">Whether it flies now.</param>
public sealed record FlyModeChangedMessage(bool Previous, bool Current);
