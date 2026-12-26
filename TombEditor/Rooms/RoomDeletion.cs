#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using TombLib.LevelData;
using TombLib.Utils;

namespace TombEditor.Rooms;

/// <summary>
/// Deletes rooms with their flip rooms, their portals and the triggers that point at them or at their objects, as one structure step of the undo history.
/// </summary>
/// <param name="editor">The editor whose level holds the rooms.</param>
public sealed class RoomDeletion(Editor editor)
{
    private readonly RoomRebuild _roomRebuild = new(editor);

    /// <summary>Deletes rooms. A level keeps at least one room, so the delete of the last ones is refused with a message.</summary>
    /// <param name="deleted">The rooms.</param>
    /// <param name="announceTriggers">
    /// Whether a delete that does not ask tells the user afterwards how many triggers went with the rooms; a caller that asked with the count before passes <see langword="false"/>.
    /// </param>
    /// <param name="confirm">Asks the user the question and tells whether to go on, or <see langword="null"/> to delete without a question.</param>
    public void Delete(IReadOnlyCollection<Room> deleted, bool announceTriggers = true, Func<string, bool>? confirm = null)
    {
        if (deleted.Count == 0)
            return;

        int count = deleted.Distinct().Count();
        HashSet<Room> rooms = [.. deleted.SelectMany(static room => room.Versions)];
        Level level = editor.Level;

        if (level.ExistingRooms.All(room => rooms.Contains(room) || rooms.Contains(room.AlternateOpposite)))
        {
            editor.SendMessage("You must have at least one room in your level.", PopupType.Error);
            return;
        }

        int pointingTriggers = DeletionNotice.CountForRooms(level, rooms);

        if (confirm is not null && !confirm(DeletionNotice.WithNotice(
            "All objects (including portals) inside rooms will be deleted and \ntriggers pointing to them will be removed.", pointingTriggers, inOtherRooms: true, count)))
        {
            return;
        }

        using var undo = new RoomStructureUndoInstance(editor.UndoManager, rooms);

        List<Room> neighbors = [.. rooms.SelectMany(static room => room.Portals).Select(static portal => portal.AdjoiningRoom).Distinct().Except(rooms)];
        List<Room> roomsWithoutTriggers = [.. rooms.SelectMany(level.DeleteRoom)];

        // The room of a deleted trigger can be a deleted room itself.
        foreach (Room room in roomsWithoutTriggers.Where(static room => room.ExistsInLevel))
        {
            editor.RoomPropertiesChange(room);
            editor.RoomSectorPropertiesChange(room);
        }

        foreach (Room neighbor in neighbors)
        {
            _roomRebuild.Rebuild(neighbor);

            if (neighbor.AlternateOpposite is { } flipRoom)
                _roomRebuild.Rebuild(flipRoom);
        }

        // The room that was selected before takes the place of a deleted one, otherwise the first room of the level.
        if (rooms.Contains(editor.SelectedRoom))
            editor.SelectRoom(editor.PreviousRoom is { } previous && !rooms.Contains(previous) ? previous : level.ExistingRooms.FirstOrDefault());

        editor.RoomListChange();
        editor.RoomGeometryChange(editor.SelectedRoom);

        undo.Push();

        if (confirm is null && announceTriggers)
            DeletionNotice.Report(editor, pointingTriggers, inOtherRooms: true, count);
    }
}
