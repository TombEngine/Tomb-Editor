#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using TombEditor.Commands;
using TombLib;
using TombLib.LevelData;
using TombLib.Utils;
using TombLib.Wad.Catalog;

namespace TombEditor.Rooms;

/// <summary>Merges rooms side by side into one room, each time as one structure step of the undo history.</summary>
/// <param name="editor">The editor whose level holds the rooms.</param>
public sealed class RoomMerging(Editor editor)
{
    /// <summary>Merges rooms. The first room, or the first one that has a flip room, takes the others in.</summary>
    /// <param name="rooms">The rooms.</param>
    /// <param name="confirmOverlap">Decides whether to go on when the rooms overlap; it gets the rooms in the order of their priority.</param>
    /// <param name="confirmOversize">Decides whether to go on when the merged room is bigger than the engine allows; it gets the size in sectors and the limit.</param>
    /// <returns>The merged room, or <see langword="null"/> when a callback declined.</returns>
    /// <exception cref="CommandRefusedException">There are fewer than two rooms.</exception>
    public Room? Merge(IReadOnlyCollection<Room> rooms, Func<IReadOnlyList<Room>, bool> confirmOverlap, Func<VectorInt2, int, bool> confirmOversize)
    {
        if (rooms.Count < 2)
            throw new CommandRefusedException("Select at least 2 rooms to merge them.", PopupType.Info);

        Level level = editor.Level;
        var merge = new RoomMerge(rooms);

        if (merge.Overlaps && !confirmOverlap(merge.Rooms))
            return null;

        int limit = level.Settings.Engine.LimitOf(Limit.RoomDimensions);

        if ((merge.Size.X > limit || merge.Size.Y > limit) && !confirmOversize(merge.Size, limit))
            return null;

        using var undo = new RoomStructureUndoInstance(editor.UndoManager, merge.Rooms);

        IReadOnlyCollection<Room> changed = merge.Run(level);

        Parallel.ForEach(changed, editor.Service<RoomRebuild>().Rebuild);

        IReadOnlyCollection<Room> withChangedTriggers = merge.PointTriggersAtKeptRoom(level);

        foreach (Room room in merge.Rooms)
        {
            if (room != merge.Kept)
                level.DeleteRoomWithAlternate(room);
        }

        if (editor.SelectedRooms.Intersect(merge.Rooms).Any())
            editor.SelectedRoom = merge.Kept;

        foreach (Room room in changed)
        {
            editor.RoomPropertiesChange(room);
            editor.RoomSectorPropertiesChange(room);
        }

        foreach (Room room in withChangedTriggers)
        {
            if (room.ExistsInLevel && !changed.Contains(room))
                editor.RoomSectorPropertiesChange(room);
        }

        editor.RoomListChange();
        undo.Push();

        return merge.Kept;
    }
}
