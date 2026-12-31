namespace TombEditor.Documents;

/// <summary>
/// Sent by the level document of the current level session (<see cref="ILevelDocument.Announce{TChange}"/>) after rooms were added to the level or removed from it.
/// </summary>
public sealed record RoomListChangedMessage : ILevelChange;
