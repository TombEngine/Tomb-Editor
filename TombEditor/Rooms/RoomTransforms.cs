#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using TombEditor.Documents;
using TombEditor.Navigation;
using TombEditor.Selection;
using TombEditor.Sessions;
using TombLib.LevelData;
using TombLib.Utils;

namespace TombEditor.Rooms;

/// <summary>Turns and mirrors rooms, each time as one structure step of the undo history.</summary>
/// <param name="session">The session of the level.</param>
/// <param name="document">The document of the level, which announces what changed.</param>
/// <param name="history">The undo history of the level.</param>
/// <param name="selection">The selection of the user.</param>
/// <param name="navigation">Selects rooms for the user.</param>
/// <param name="roomRebuild">Builds the geometry of the rooms again.</param>
public sealed class RoomTransforms(
    LevelSession session,
    ILevelDocument document,
    EditorUndoManager history,
    ISelectionService selection,
    RoomNavigation navigation,
    RoomRebuild roomRebuild)
{
    /// <summary>Turns or mirrors rooms together with their flip rooms. New rooms take the place of the old ones.</summary>
    /// <param name="rooms">The rooms.</param>
    /// <param name="transformation">The turn or the mirror.</param>
    /// <param name="confirmOutsidePortalRemoval">Tells whether to go on without the portals that lead to other rooms. It is only asked when there are such portals.</param>
    /// <param name="select">
    /// Whether to select the new rooms and reset the camera. Otherwise the selection and the camera stay as they are, except that the new room of a selected room takes its place, because the old
    /// one is no longer in the level.
    /// </param>
    /// <returns>The new rooms, in the order of the rooms with their flip rooms, or <see langword="null"/> when <paramref name="confirmOutsidePortalRemoval"/> declined.</returns>
    public IReadOnlyList<Room>? Transform(
        IReadOnlyList<Room> rooms,
        RectTransformation transformation,
        Func<IReadOnlyList<PortalInstance>, bool> confirmOutsidePortalRemoval,
        bool select = true)
    {
        // The state is recorded before the question, because the portals that go after it change the rooms outside too, and the undo has to bring those portals back.
        using var undo = new RoomStructureUndoInstance(history, rooms);

        if (!Room.RemoveOutsidePortals(session.Level, rooms, confirmOutsidePortalRemoval))
        {
            undo.Discard();
            return null;
        }

        // The rooms that the level replaces, in the order in which it gives the new ones.
        Room[] oldRooms = [.. rooms.SelectMany(static room => room.Versions).Distinct()];
        IReadOnlyList<Room> newRooms = session.Level.TransformRooms(rooms, transformation);

        foreach (Room room in newRooms)
            roomRebuild.Rebuild(room);

        if (select)
            navigation.SelectRoomsAndResetCamera(newRooms);
        else
            ReplaceInSelection(oldRooms, newRooms);

        document.AnnounceRoomListChange();

        foreach (Room room in newRooms)
        {
            document.AnnounceRoomGeometryChange(room);
            document.AnnounceRoomSectorPropertiesChange(room);
        }

        // The triggers of the other rooms that hold a transformed room point at the new room now.
        foreach (Room room in session.Level.FindTriggersPointingAt([], newRooms).Select(static trigger => trigger.Room).Distinct().Except(newRooms))
            document.AnnounceRoomSectorPropertiesChange(room);

        undo.Push();

        return newRooms;
    }

    private void ReplaceInSelection(Room[] oldRooms, IReadOnlyList<Room> newRooms)
    {
        IReadOnlyList<Room> selected = selection.Rooms;

        if (selected.Any(oldRooms.Contains))
            navigation.SelectRooms([.. selected.Select(room => Array.IndexOf(oldRooms, room) is var index and >= 0 ? newRooms[index] : room)]);
    }
}
