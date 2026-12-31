#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using TombEditor.Documents;
using TombEditor.Navigation;
using TombEditor.Selection;
using TombEditor.Sessions;
using TombLib.LevelData;
using TombLib.LevelData.RoomEditing;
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
    /// <param name="rooms">The rooms, of which each stands for its flip room too.</param>
    /// <param name="transformation">The turn or the mirror.</param>
    /// <param name="confirmOutsidePortalRemoval">Tells whether to go on without the portals that lead to other rooms. It is only asked when there are such portals.</param>
    /// <param name="keepsView">Whether the camera stays and the user has the same things selected as before; otherwise the new rooms are selected, and the camera is reset.</param>
    /// <returns>The new rooms, in the order of the rooms with their flip rooms, or <see langword="null"/> when <paramref name="confirmOutsidePortalRemoval"/> declined.</returns>
    public IReadOnlyList<Room>? Transform(
        IReadOnlyList<Room> rooms,
        RectTransformation transformation,
        Func<IReadOnlyList<PortalInstance>, bool> confirmOutsidePortalRemoval,
        bool keepsView = false)
    {
        rooms = [.. rooms.SelectMany(static room => room.Versions).Distinct()];

        // The state is recorded before the question, because the portals that go after it change the rooms outside too, and the undo has to bring those portals back.
        using var undo = new RoomStructureUndoInstance(history, rooms);

        Room[] cutOff = [.. NeighborPortals.FindOutside(rooms.ToHashSet()).SelectMany(static portal => portal.AdjoiningRoom.Versions).Distinct()];

        if (!NeighborPortals.RemoveOutside(session.Level, rooms, confirmOutsidePortalRemoval))
        {
            undo.Discard();
            return null;
        }

        IReadOnlyList<Room> newRooms = session.Level.TransformRooms(rooms, transformation);

        // The rooms outside have walls where their portals were.
        foreach (Room room in newRooms.Concat(cutOff))
            roomRebuild.Rebuild(room);

        if (keepsView)
        {
            SelectionFollow.Follow(selection, rooms.Zip(newRooms).ToDictionary(static pair => pair.First, static pair => pair.Second),
                (room, sectors) => SectorRegion.FromRectangles(sectors.ToRectangles().Select(area => transformation.TransformRect(area, room.SectorSize))),
                keepsArrow: false);
        }
        else
        {
            navigation.SelectRoomsAndResetCamera(newRooms);
        }

        document.AnnounceRoomListChange();

        foreach (Room room in newRooms.Concat(cutOff))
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
}
