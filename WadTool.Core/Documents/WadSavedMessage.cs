using WadTool.Sessions;

namespace WadTool.Documents;

/// <summary>
/// Sent on the messenger of WadTool after an open wad was saved to its file (<see cref="WadDocumentState.NotifySaved"/>). <see cref="UnsavedChangesMarkedMessage"/> does not tell that: an
/// open and an undo clear the mark too.
/// </summary>
/// <param name="Session">The session of the wad; a recipient compares it with the sessions of the workspace to know the role.</param>
public sealed record WadSavedMessage(WadSession Session);
