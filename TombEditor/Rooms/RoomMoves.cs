#nullable enable

using System;
using System.Collections.Generic;
using TombEditor.Documents;
using TombLib;
using TombLib.LevelData;

namespace TombEditor.Rooms;

/// <summary>
/// Moves rooms in the level and tells the views. A move is no undo step by itself: a drag of the mouse makes many moves and records one step at its end
/// (<see cref="EditorUndoManager.PushRoomsMoved"/>).
/// </summary>
/// <param name="document">The document of the level, which announces what changed.</param>
/// <param name="rebuild">Builds the geometry of a room again.</param>
public sealed class RoomMoves(ILevelDocument document, Action<Room> rebuild)
{
    /// <summary>Initializes a new instance of the <see cref="RoomMoves"/> class.</summary>
    /// <param name="document">The document of the level, which announces what changed.</param>
    /// <param name="roomRebuild">Builds the geometry of the rooms again.</param>
    public RoomMoves(ILevelDocument document, RoomRebuild roomRebuild)
        : this(document, roomRebuild.Rebuild)
    { }

    /// <summary>Moves rooms, and rebuilds the ones that a portal connects across the edge of the moved rooms.</summary>
    /// <param name="rooms">The rooms.</param>
    /// <param name="delta">The distance: sectors in X and Z, world units in Y.</param>
    public void Move(IEnumerable<Room> rooms, VectorInt3 delta)
    {
        HashSet<Room> moved = [.. rooms];

        foreach (Room room in RoomPositions.Move(moved, delta))
        {
            rebuild(room);
            document.AnnounceRoomGeometryChange(room);
            document.AnnounceRoomSectorPropertiesChange(room);
        }

        foreach (Room room in moved)
            document.AnnounceRoomPositionChange(room);
    }
}
