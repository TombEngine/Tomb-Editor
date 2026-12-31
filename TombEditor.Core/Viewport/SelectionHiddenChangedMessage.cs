namespace TombEditor.Viewport;

/// <summary>
/// Sent on the messenger of the program after the outline of the selected object was hidden or shown again (<see cref="IViewportService.HideSelection"/>).
/// </summary>
/// <param name="Previous">Whether it was hidden before the change.</param>
/// <param name="Current">Whether it is hidden now.</param>
public sealed record SelectionHiddenChangedMessage(bool Previous, bool Current);
