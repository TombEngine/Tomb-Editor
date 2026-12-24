#nullable enable

using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.SectorStructs;

namespace TombEditor.Rooms;

/// <summary>Crops or grows rooms, each as one structure step of the undo history.</summary>
/// <param name="editor">The editor whose level holds the rooms.</param>
public sealed class RoomCropping(Editor editor)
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
        using var undo = new RoomStructureUndoInstance(editor.UndoManager, [room]);

        HashSet<Room> changed = [.. room.Portals.Select(static portal => portal.AdjoiningRoom)];

        if (room.AlternateOpposite is { } flipRoom)
            flipRoom.Resize(editor.Level, area, flipRoom.GetLowestCorner(), flipRoom.GetHighestCorner(), useFloor);

        room.Resize(editor.Level, area, room.GetLowestCorner(), room.GetHighestCorner(), useFloor);
        Room.FixupNeighborPortals(editor.Level, [room], [room], ref changed);
        Parallel.ForEach(changed, new RoomRebuild(editor).Rebuild);

        if ((editor.SelectedRoom == room || editor.SelectedRoom == room.AlternateOpposite) && editor.SelectedSectors.Valid)
            KeepSelectedSectors(area);

        foreach (Room changedRoom in changed)
        {
            editor.RoomPropertiesChange(changedRoom);
            editor.RoomSectorPropertiesChange(changedRoom);
        }

        undo.Push();
    }

    private void KeepSelectedSectors(RectangleInt2 area)
    {
        SectorSelection selection = editor.SelectedSectors;
        SectorRegion kept = selection.Region.Intersect(area).Translate(-area.Start);

        if (kept.IsEmpty)
        {
            editor.SelectedSectors = SectorSelection.None;
        }
        else
        {
            selection.Region = kept;
            editor.SelectedSectors = selection;
        }
    }
}
