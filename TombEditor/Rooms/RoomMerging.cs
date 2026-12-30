#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using TombEditor.Commands;
using TombEditor.Documents;
using TombEditor.Selection;
using TombEditor.Sessions;
using TombLib;
using TombLib.LevelData;
using TombLib.Utils;
using TombLib.Wad.Catalog;

namespace TombEditor.Rooms;

/// <summary>Merges rooms side by side into one room, each time as one structure step of the undo history.</summary>
/// <param name="session">The session of the level.</param>
/// <param name="document">The document of the level, which announces what changed.</param>
/// <param name="history">The undo history of the level.</param>
/// <param name="selection">The selection of the user.</param>
/// <param name="roomRebuild">Builds the geometry of the rooms again.</param>
public sealed class RoomMerging(
    LevelSession session,
    ILevelDocument document,
    EditorUndoManager history,
    ISelectionService selection,
    RoomRebuild roomRebuild)
{
    /// <summary>Merges rooms. The first room, or the first one that has a flip room, takes the others in.</summary>
    /// <param name="rooms">The rooms.</param>
    /// <param name="confirmOverlap">Decides whether to go on when the rooms overlap; it gets the rooms in the order of their priority.</param>
    /// <param name="confirmOversize">Decides whether to go on when the merged room is bigger than the engine allows; it gets the size in sectors and the limit.</param>
    /// <param name="keepsView">Whether the user has the same things selected as before, and the merged room where one of the rooms was; otherwise only the merged room is selected then.</param>
    /// <param name="replaced">Hears of each portal, trigger and ghost block that a copy takes the place of (<see cref="RoomMerge.Run"/>).</param>
    /// <returns>The merged room, or <see langword="null"/> when a callback declined.</returns>
    /// <exception cref="CommandRefusedException">There are fewer than two rooms.</exception>
    public Room? Merge(IReadOnlyCollection<Room> rooms, Func<IReadOnlyList<Room>, bool> confirmOverlap, Func<VectorInt2, int, bool> confirmOversize,
        bool keepsView = false, Action<SectorBasedObjectInstance, SectorBasedObjectInstance>? replaced = null)
    {
        if (rooms.Count < 2)
            throw new CommandRefusedException("Select at least 2 rooms to merge them.", PopupType.Info);

        Level level = session.Level;
        var merge = new RoomMerge(rooms);

        if (merge.Overlaps && !confirmOverlap(merge.Rooms))
            return null;

        int limit = level.Settings.Engine.LimitOf(Limit.RoomDimensions);

        if ((merge.Size.X > limit || merge.Size.Y > limit) && !confirmOversize(merge.Size, limit))
            return null;

        using var undo = new RoomStructureUndoInstance(history, merge.Rooms);

        Dictionary<Room, VectorInt2> places = merge.Rooms.SelectMany(static room => room.Versions).ToDictionary(static room => room, static room => room.SectorPos);
        Dictionary<Room, Room> replacements = places.Keys.ToDictionary(static room => room, room => room.IsAlternate && merge.Kept.AlternateOpposite is { } flipRoom ? flipRoom : merge.Kept);
        IReadOnlyCollection<Room> changed = merge.Run(level, replaced);

        Parallel.ForEach(changed, roomRebuild.Rebuild);

        IReadOnlyCollection<Room> withChangedTriggers = merge.PointTriggersAtKeptRoom(level);

        foreach (Room room in merge.Rooms)
        {
            if (room != merge.Kept)
                level.DeleteRoomWithAlternate(room);
        }

        // The merged room that is the first of several selected ones leaves them selected.
        if (keepsView)
            SelectionFollow.Follow(selection, replacements, (room, sectors) => sectors.Translate(places[room] - merge.Kept.SectorPos));
        else if (selection.Rooms.Intersect(merge.Rooms).Any() && selection.Room != merge.Kept)
            selection.SelectRooms([merge.Kept]);

        foreach (Room room in changed)
        {
            document.AnnounceRoomGeometryChange(room);
            document.AnnounceRoomPropertiesChange(room);
            document.AnnounceRoomSectorPropertiesChange(room);
        }

        foreach (Room room in withChangedTriggers)
        {
            if (room.ExistsInLevel && !changed.Contains(room))
                document.AnnounceRoomSectorPropertiesChange(room);
        }

        document.AnnounceRoomListChange();
        undo.Push();

        return merge.Kept;
    }
}
