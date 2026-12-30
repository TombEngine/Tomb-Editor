#nullable enable

using System;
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
    /// something), and what is selected stays on its place in the level.
    /// </summary>
    /// <param name="room">The room.</param>
    /// <param name="area">The area that the room keeps, in its present sectors and with the border walls.</param>
    /// <param name="useFloor">Whether a side that grows continues the floor and the ceiling; otherwise the new sectors are walls.</param>
    public void Crop(Room room, RectangleInt2 area, bool useFloor)
    {
        using var undo = new RoomStructureUndoInstance(history, [room]);

        List<(ObjectInstance Old, ObjectInstance Copy)> replaced = [];
        IReadOnlySet<Room> changed = Resize(session.Level, room, area, useFloor, (old, copy) => replaced.Add((old, copy)));

        Parallel.ForEach(changed, roomRebuild.Rebuild);
        KeepSelection(room, area, replaced);

        foreach (Room changedRoom in changed)
        {
            document.AnnounceRoomGeometryChange(changedRoom);
            document.AnnounceRoomPropertiesChange(changedRoom);
            document.AnnounceRoomSectorPropertiesChange(changedRoom);
        }

        undo.Push();
    }

    /// <summary>Gives a room and its flip room the size of an area and cuts the portals of the neighbors, without building a room, an undo step or a message.</summary>
    /// <param name="level">The level of the room.</param>
    /// <param name="room">The room.</param>
    /// <param name="area">The area that the room keeps, in its present sectors and with the border walls.</param>
    /// <param name="useFloor">Whether a side that grows continues the floor and the ceiling; otherwise the new sectors are walls.</param>
    /// <param name="replaced">Hears of each portal, trigger and ghost block that a copy takes the place of, first the old one.</param>
    /// <returns>The rooms to build.</returns>
    internal static IReadOnlySet<Room> Resize(Level level, Room room, RectangleInt2 area, bool useFloor, Action<SectorBasedObjectInstance, SectorBasedObjectInstance>? replaced = null)
    {
        HashSet<Room> changed = [.. room.Portals.Select(static portal => portal.AdjoiningRoom)];

        if (room.AlternateOpposite is { } flipRoom)
            RoomArea.Resize(flipRoom, level, area, flipRoom.GetLowestCorner(), flipRoom.GetHighestCorner(), useFloor, replaced);

        RoomArea.Resize(room, level, area, room.GetLowestCorner(), room.GetHighestCorner(), useFloor, replaced);
        NeighborPortals.Fixup(level, [room], [room], ref changed, replaced);

        return changed;
    }

    /// <summary>Keeps the selected sectors of a room that got the size of an area on their place in the level, and selects what took the place of a selected object.</summary>
    /// <param name="room">The room.</param>
    /// <param name="area">The area, in the sectors that the room had before.</param>
    /// <param name="replaced">The objects that a copy took the place of (<see cref="Resize"/>).</param>
    internal void KeepSelection(Room room, RectangleInt2 area, IReadOnlyCollection<(ObjectInstance Old, ObjectInstance Copy)> replaced)
    {
        KeepSelectedSectors(room, area);

        foreach (ObjectInstance gone in selection.Objects.Where(static instance => instance is not ObjectGroup && instance.Room is null).ToList())
        {
            if (replaced.FirstOrDefault(pair => pair.Old == gone && pair.Copy.Room is not null).Copy is { } copy)
                selection.Replace(gone, copy);
            else
                selection.Forget(gone);
        }
    }

    private void KeepSelectedSectors(Room room, RectangleInt2 area)
    {
        if ((selection.Room != room && selection.Room != room.AlternateOpposite) || !selection.Sectors.Valid)
            return;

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
