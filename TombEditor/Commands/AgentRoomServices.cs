#nullable enable

using TombEditor.Rooms;
using TombEditor.Selection;
using TombEditor.Sessions;

namespace TombEditor.Commands;

/// <summary>
/// The cores of the Rooms commands that make or move rooms, as an agent runs them: they leave the selection of the user alone, and hold a move to whole clicks.
/// </summary>
/// <param name="session">The session of the level.</param>
/// <param name="selection">The selection of the user.</param>
/// <param name="history">The undo history of the level.</param>
/// <param name="newRooms">Makes and copies rooms.</param>
/// <param name="roomMoves">Moves rooms.</param>
/// <param name="roomTransforms">Rotates and mirrors rooms.</param>
/// <param name="adjoiningRooms">Makes rooms next to rooms.</param>
public sealed class AgentRoomServices(
    LevelSession session,
    ISelectionService selection,
    EditorUndoManager history,
    NewRooms newRooms,
    RoomMoves roomMoves,
    RoomTransforms roomTransforms,
    AdjoiningRooms adjoiningRooms)
    : RoomServices(session, selection, history, newRooms, roomMoves, roomTransforms, adjoiningRooms, selectResults: false);
