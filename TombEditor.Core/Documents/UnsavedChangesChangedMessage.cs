namespace TombEditor.Documents;

/// <summary>
/// Sent on the messenger of the program after the level of the current level session got changes that were not saved, or was saved (<see cref="ILevelDocument.MarkChanged"/>,
/// <see cref="ILevelDocument.MarkSaved"/>). It is sent once per change of the flag, never for a mark that leaves it as it was. A document whose session ended sends nothing.
/// </summary>
/// <param name="Previous">Whether the level had unsaved changes before.</param>
/// <param name="Current">Whether the level has unsaved changes now.</param>
public sealed record UnsavedChangesChangedMessage(bool Previous, bool Current);
