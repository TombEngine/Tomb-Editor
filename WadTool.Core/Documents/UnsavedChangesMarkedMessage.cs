using WadTool.Sessions;

namespace WadTool.Documents;

/// <summary>
/// Sent on the messenger of WadTool after the unsaved mark of an open wad was set or cleared (<see cref="WadDocumentState"/>). It is sent at every mark, also when the mark had that value:
/// a mark that is set again records one more change that no undo step holds, and a mark that is cleared again records a save, which can give the wad another file name.
/// </summary>
/// <param name="Session">The session of the wad; a recipient compares it with the sessions of the workspace to know the role.</param>
/// <param name="HasUnsavedChanges">Whether the wad has changes that its file does not hold, which is the value of the mark now.</param>
public sealed record UnsavedChangesMarkedMessage(WadSession Session, bool HasUnsavedChanges);
