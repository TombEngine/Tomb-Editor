using TombLib.LevelData;

namespace TombEditor.Documents;

/// <summary>
/// Sent by the level document of the current level session (<see cref="ILevelDocument.Announce{TChange}"/>) after a property of a room changed: its name, its flags, its
/// reverberation, its alternate room or another setting of the room as a whole.
/// </summary>
/// <param name="Room">The room.</param>
public sealed record RoomPropertiesChangedMessage(Room Room) : ILevelChange;
