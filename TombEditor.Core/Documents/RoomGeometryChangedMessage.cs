using TombLib.LevelData;

namespace TombEditor.Documents;

/// <summary>
/// Sent by the level document of the current level session (<see cref="ILevelDocument.Announce{TChange}"/>) after the geometry of a room changed: the room moved, or sectors were
/// raised, lowered or reshaped. The textures, the properties and the objects of a room have messages of their own.
/// </summary>
/// <param name="Room">The room.</param>
public sealed record RoomGeometryChangedMessage(Room Room) : ILevelChange;
