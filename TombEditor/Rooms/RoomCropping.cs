#nullable enable

using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using TombEditor.Documents;
using TombEditor.Selection;
using TombEditor.Sessions;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.RoomEditing;

namespace TombEditor.Rooms;

/// <summary>Crops or grows rooms, each as one structure step of the undo history.</summary>
/// <param name="session">The session of the level.</param>
/// <param name="document">The document of the level, which announces what changed.</param>
/// <param name="history">The undo history of the level.</param>
/// <param name="selection">The selection of the user.</param>
/// <param name="roomRebuild">Builds the geometry of the rooms again.</param>
public sealed class RoomCropping(
    LevelSession session,
    ILevelDocument document,
    EditorUndoManager history,
    ISelectionService selection,
    RoomRebuild roomRebuild)
{
    /// <summary>
    /// Gives a room and its flip room the size of an area. What lies outside goes (<see cref="TombLib.LevelData.RoomEditing.RoomResize.RemovesPortalsOrTriggers"/> tells whether there is
    /// something), and the selected sectors stay on their place in the level.
    /// </summary>
    /// <param name="room">The room.</param>
    /// <param name="area">The area that the room keeps, in its present sectors and with the border walls.</param>
    /// <param name="useFloor">Whether a side that grows continues the floor and the ceiling; otherwise the new sectors are walls.</param>
    public void Crop(Room room, RectangleInt2 area, bool useFloor)
    {
        using var undo = new RoomStructureUndoInstance(history, [room]);

        HashSet<Room> changed = [.. room.Portals.Select(static portal => portal.AdjoiningRoom)];

        if (room.AlternateOpposite is { } flipRoom)
            RoomArea.Resize(flipRoom, session.Level, area, flipRoom.GetLowestCorner(), flipRoom.GetHighestCorner(), useFloor);

        RoomArea.Resize(room, session.Level, area, room.GetLowestCorner(), room.GetHighestCorner(), useFloor);
        NeighborPortals.Fixup(session.Level, [room], [room], ref changed);
        Parallel.ForEach(changed, roomRebuild.Rebuild);

        if ((selection.Room == room || selection.Room == room.AlternateOpposite) && selection.Sectors.Valid)
            KeepSelectedSectors(area);

        foreach (Room changedRoom in changed)
        {
            document.AnnounceRoomPropertiesChange(changedRoom);
            document.AnnounceRoomSectorPropertiesChange(changedRoom);
        }

        undo.Push();
    }

    private void KeepSelectedSectors(RectangleInt2 area)
    {
        SectorSelection sectors = selection.Sectors;
        SectorRegion kept = sectors.Region.Intersect(area).Translate(-area.Start);

        if (kept.IsEmpty)
        {
            selection.SelectSectors(SectorSelection.None);
        }
        else
        {
            sectors.Region = kept;
            selection.SelectSectors(sectors);
        }
    }
}
