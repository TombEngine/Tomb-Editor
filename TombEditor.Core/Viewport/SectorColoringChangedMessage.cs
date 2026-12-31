namespace TombEditor.Viewport;

/// <summary>
/// Sent on the messenger of the program after a step of the animation that brings the color of a kind of sector forward (<see cref="ISectorColoring.SetPriority"/>), several times
/// a second while it runs; the views that draw sectors draw again.
/// </summary>
public sealed record SectorColoringChangedMessage;
