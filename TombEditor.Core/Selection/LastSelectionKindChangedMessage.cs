namespace TombEditor.Selection;

/// <summary>
/// Sent on the messenger of the program after <see cref="ISelectionService.LastKind"/> of the current level session changed while the same objects and sectors stay selected, as when the user clicks the
/// selected sectors again after an object. A change of the objects or the sectors is announced by the message of that change alone.
/// </summary>
/// <param name="Current">What was selected last.</param>
public sealed record LastSelectionKindChangedMessage(LastSelectionType Current);
