namespace TombEditor.Selection;

/// <summary>
/// Sent on the messenger of the editor after the sector selection of the current level session changed. It is sent once per change and never for a selection equal to the one before.
/// </summary>
/// <param name="Previous">The selection before the change.</param>
/// <param name="Current">The selection after the change. A recipient that needs the latest value reads <see cref="ISectorSelectionService.Selected"/>: another recipient may have changed it again.</param>
public sealed record SectorSelectionChangedMessage(SectorSelection Previous, SectorSelection Current);
