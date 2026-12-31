using System.Collections.Generic;
using System.Numerics;
using TombLib.LevelData;
using TombLib.LevelData.AddedFaces;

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

    /// <summary>Lights rooms at once in every mode, each once.</summary>
    /// <param name="rooms">The rooms.</param>
    /// <param name="inBestQuality">Whether they are lit in the best quality instead of that of the light preview of the settings, until something lights them again.</param>
    void LightRooms(IEnumerable<Room> rooms, bool inBestQuality);

    /// <summary>
    /// Gets the light of each vertex of the faces of a room as the lighting mode shows it before the rooms are matched at their portals. The light of an outdated room is calculated beside the room: the room stays
    /// outdated, and nothing is announced. It is kept until the room is outdated by another change.
    /// </summary>
    /// <param name="room">The room.</param>
    /// <returns>The light, in the order of <see cref="RoomFaces.Colors"/>.</returns>
    IReadOnlyList<Vector3> GetLight(Room room);

    /// <summary>Gets the light of each corner of the added faces of a room (<see cref="Room.Added"/>), by the same rules as <see cref="GetLight"/>.</summary>
    /// <param name="room">The room.</param>
    /// <returns>The light, in the order of <see cref="AddedRoomFaces.Colors"/>; empty when the room has no added faces.</returns>
    IReadOnlyList<Vector3> GetAddedLight(Room room);

    /// <summary>
    /// Follows the quality of the light preview of the settings: when it differs from the quality that the rooms were last lit at, every room of the level is updated as by
    /// <see cref="UpdateRooms"/>. The quality of the session starts as the one of the settings when the session started.
    /// </summary>
    void FollowPreviewQuality();
}
