using WadTool.Sessions;

namespace WadTool.Documents;

/// <summary>
/// Sent on the messenger of WadTool after the content of an open wad changed: objects were added, removed, replaced or edited (<see cref="WadDocumentState.NotifyChanged"/>). A wad
/// that takes a role is announced by <see cref="WadSessionChangedMessage"/> instead.
/// </summary>
/// <param name="Session">The session of the wad that changed; a recipient compares it with the sessions of the workspace to know the role.</param>
public sealed record WadChangedMessage(WadSession Session);
