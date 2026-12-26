using TombLib.LevelData;

namespace TombEditor.Documents;

/// <summary>
/// Sent by the level document of the current level session (<see cref="ILevelDocument.Announce{TChange}"/>) after a property of the sectors of a room changed: a trigger, a portal,
/// a flag such as monkey swing or climbing, or the kind of a sector.
/// </summary>
/// <param name="Room">The room.</param>
public sealed record RoomSectorPropertiesChangedMessage(Room Room) : ILevelChange;
