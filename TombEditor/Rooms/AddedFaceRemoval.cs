#nullable enable

using System.Collections.Generic;
using System.Linq;
using TombEditor.Selection;
using TombLib;
using TombLib.LevelData;

namespace TombEditor.Rooms;

/// <summary>Removes the faces that extensions added to rooms, which works without the extensions.</summary>
/// <param name="selection">The selection of the user.</param>
/// <param name="history">The undo history of the level.</param>
/// <param name="roomRebuild">Builds the geometry of the rooms again.</param>
public sealed class AddedFaceRemoval(ISelectionService selection, EditorUndoManager history, RoomRebuild roomRebuild)
{
    /// <summary>Removes all of them from the selected rooms as one step, also those that rest because their sector does not have the face at the moment.</summary>
    public void RemoveFromSelectedRooms()
    {
        HashSet<Room> rooms = [.. selection.Rooms.Where(static room => room.Added is not null)];

        if (rooms.Count == 0)
            return;

        history.RecordGeometry(rooms, () =>
        {
            foreach (Room room in rooms)
            {
                foreach (Sector sector in room.Sectors)
                    sector.Looks.RemoveAddedFaces(static _ => true);
            }

            roomRebuild.RebuildAreas(new Dictionary<Room, RectangleInt2>(), rooms);
        });
    }
}
