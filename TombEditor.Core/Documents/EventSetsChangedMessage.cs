namespace TombEditor.Documents;

/// <summary>
/// Sent by the level document of the current level session (<see cref="ILevelDocument.Announce{TChange}"/>) after the event sets of the level changed, which volumes and global
/// events run.
/// </summary>
public sealed record EventSetsChangedMessage : ILevelChange;
