using TombLib.LevelData;

namespace TombEditor.Documents;

/// <summary>
/// Sent by the level document of the current level session (<see cref="ILevelDocument.Announce{TChange}"/>) after a room was moved to another position.
/// </summary>
/// <param name="Room">The room.</param>
public sealed record RoomPositionChangedMessage(Room Room) : ILevelChange;
