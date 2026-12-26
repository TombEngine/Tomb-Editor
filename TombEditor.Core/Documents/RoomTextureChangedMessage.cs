using TombLib.LevelData;

namespace TombEditor.Documents;

/// <summary>
/// Sent by the level document of the current level session (<see cref="ILevelDocument.Announce{TChange}"/>) after the textures applied to the faces of a room changed.
/// </summary>
/// <param name="Room">The room.</param>
public sealed record RoomTextureChangedMessage(Room Room) : ILevelChange;
