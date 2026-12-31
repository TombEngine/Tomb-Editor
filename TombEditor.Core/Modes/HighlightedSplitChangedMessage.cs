namespace TombEditor.Modes;

/// <summary>
/// Sent on the messenger of the program after the highlighted split changed (<see cref="IModeService.HighlightSplit"/>). It is a message of its own because it follows a key that
/// is held down.
/// </summary>
/// <param name="Previous">The split before the change, 0 for none.</param>
/// <param name="Current">The split after the change, 0 for none.</param>
public sealed record HighlightedSplitChangedMessage(int Previous, int Current);
