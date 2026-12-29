using System.Collections.Generic;
using TombLib.LevelData;

namespace TombEditor.Lighting;

/// <summary>
/// The lighting of the rooms of one level session: the lights of a room are baked into its geometry at the quality of the light preview of the settings. In the lighting
/// mode a change is lit at once, so the user sees the light while editing it; in the other modes the room is marked as outdated (<see cref="Room.PendingRelight"/>) and lit
/// when the user enters the lighting mode, before the views hear of the mode. Every room that is lit is announced with <see cref="RoomsRelitMessage"/>.
/// </summary>
/// <remarks>The members run on the UI thread of the editor. Once the session ended, they change no room and announce nothing.</remarks>
public interface ILevelLighting
{
    /// <summary>Lights a room whose lights changed at once in the lighting mode, or marks its lighting as outdated in the other modes.</summary>
    /// <param name="room">The room.</param>
    void UpdateRoom(Room room);

    /// <summary>Lights rooms whose lights changed at once in the lighting mode, each once, or marks their lighting as outdated in the other modes.</summary>
    /// <param name="rooms">The rooms.</param>
    void UpdateRooms(IEnumerable<Room> rooms);

    /// <summary>Lights those of the rooms at once whose lighting is outdated, in every mode, for a reader of their light. The level does not count as changed.</summary>
    /// <param name="rooms">The rooms.</param>
    void LightPending(IEnumerable<Room> rooms);

    /// <summary>
    /// Follows the quality of the light preview of the settings: when it differs from the quality that the rooms were last lit at, every room of the level is updated as by
    /// <see cref="UpdateRooms"/>. The quality of the session starts as the one of the settings when the session started.
    /// </summary>
    void FollowPreviewQuality();
}
