namespace TombEditor.Selection;

/// <summary>
/// Sent on the messenger of the program after the sectors that the pointer highlights changed. It is a message of its own because it follows the pointer and comes often.
/// </summary>
/// <param name="Previous">The highlight before the change.</param>
/// <param name="Current">The highlight after the change.</param>
public sealed record SectorHighlightChangedMessage(SectorSelection Previous, SectorSelection Current);
