namespace WadTool.Sessions;

/// <summary>
/// Sent on the messenger of WadTool after another wad session took a role, or the role was left empty. The previous session still works while the message is delivered and ends right
/// after; the session of the other role is untouched. The main selection is repaired already when the message is sent (<see cref="IWadWorkspace.Open"/>).
/// </summary>
/// <param name="Area">The role that changed.</param>
/// <param name="Previous">The session that had the role before, or <see langword="null"/> when the role was empty.</param>
/// <param name="Current">The session that has the role now, or <see langword="null"/> when the role was closed.</param>
public sealed record WadSessionChangedMessage(WadArea Area, WadSession? Previous, WadSession? Current);
