#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using TombEditor.Documents;
using TombEditor.Navigation;
using TombEditor.Notifications;
using TombEditor.Selection;
using TombEditor.Sessions;
using TombLib.LevelData;
using TombLib.Utils;

namespace TombEditor.Rooms;

/// <summary>
/// Deletes rooms with their flip rooms, their portals and the triggers that point at them or at their objects, as one structure step of the undo history.
/// </summary>
/// <param name="session">The session of the level.</param>
/// <param name="document">The document of the level, which announces what changed.</param>
/// <param name="history">The undo history of the level.</param>
/// <param name="selection">The selection of the user.</param>
/// <param name="navigation">Selects rooms for the user.</param>
/// <param name="notifications">Shows messages to the user.</param>
/// <param name="roomRebuild">Builds the geometry of the rooms again.</param>
public sealed class RoomDeletion(
    LevelSession session,
    ILevelDocument document,
    EditorUndoManager history,
    ISelectionService selection,
    RoomNavigation navigation,
    INotificationService notifications,
    RoomRebuild roomRebuild)
{
    /// <summary>Deletes rooms. A level keeps at least one room, so the delete of the last ones is refused with a message.</summary>
    /// <param name="deleted">The rooms.</param>
    /// <param name="announceTriggers">
    /// Whether a delete that does not ask tells the user afterwards how many triggers went with the rooms; a caller that asked with the count before passes <see langword="false"/>.
    /// </param>
    /// <param name="confirm">Asks the user the question and tells whether to go on, or <see langword="null"/> to delete without a question.</param>
    /// <returns><see langword="false"/> when it did nothing.</returns>
    public bool Delete(IReadOnlyCollection<Room> deleted, bool announceTriggers = true, Func<string, bool>? confirm = null)
    {
        if (deleted.Count == 0)
            return false;

        int count = deleted.Distinct().Count();
        HashSet<Room> rooms = [.. deleted.SelectMany(static room => room.Versions)];
        Level level = session.Level;

        if (level.ExistingRooms.All(room => rooms.Contains(room) || rooms.Contains(room.AlternateOpposite)))
        {
            notifications.Refuse("You must have at least one room in your level.", PopupType.Error);
            return false;
        }

        int pointingTriggers = DeletionNotice.CountForRooms(level, rooms);

        if (confirm is not null && !confirm(DeletionNotice.WithNotice(
            "All objects (including portals) inside rooms will be deleted and \ntriggers pointing to them will be removed.", pointingTriggers, inOtherRooms: true, count)))
        {
            return false;
        }

        using var undo = new RoomStructureUndoInstance(history, rooms);

        List<Room> neighbors = [.. rooms.SelectMany(static room => room.Portals).Select(static portal => portal.AdjoiningRoom).Distinct().Except(rooms)];
        List<Room> roomsWithoutTriggers = [.. rooms.SelectMany(level.DeleteRoom)];

        // The room of a deleted trigger can be a deleted room itself.
        foreach (Room room in roomsWithoutTriggers.Where(static room => room.ExistsInLevel))
        {
            document.AnnounceRoomPropertiesChange(room);
            document.AnnounceRoomSectorPropertiesChange(room);
        }

        foreach (Room neighbor in neighbors)
        {
            roomRebuild.Rebuild(neighbor);

            if (neighbor.AlternateOpposite is { } flipRoom)
                roomRebuild.Rebuild(flipRoom);
        }

        // The room that was selected before takes the place of a deleted one, otherwise the first room of the level.
        if (selection.Room is { } selected && rooms.Contains(selected))
            navigation.SelectRoom(selection.PreviousRoom is { } previous && !rooms.Contains(previous) ? previous : level.ExistingRooms.First());

        document.AnnounceRoomListChange();

        // The faces that a portal took the place of are there again.
        foreach (Room changed in neighbors.SelectMany(static neighbor => neighbor.Versions).Append(selection.Room).OfType<Room>().Distinct())
            document.AnnounceRoomGeometryChange(changed);

        undo.Push();

        if (confirm is null && announceTriggers)
            DeletionNotice.Report(notifications, pointingTriggers, inOtherRooms: true, count);

        return true;
    }
}
