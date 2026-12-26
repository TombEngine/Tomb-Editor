#nullable enable

using Nickelony.Toolkit.MessageBox;
using System;
using System.Collections.Generic;
using System.Linq;
using TombEditor.Documents;
using TombEditor.Notifications;
using TombEditor.Settings;
using TombLib.LevelData;
using TombLib.Utils;
using TombLib.Workbench.Settings;

namespace TombEditor.Rooms;

/// <summary>The rooms whose position is locked, which a move of the user does not take along.</summary>
/// <param name="document">The document of the level, which announces what changed.</param>
/// <param name="history">The undo history of the level.</param>
/// <param name="settings">The settings, which say whether a locked room is a question or only a message.</param>
/// <param name="notifications">Shows messages to the user.</param>
public sealed class LockedRooms(ILevelDocument document, EditorUndoManager history, ISettings settings, INotificationService notifications)
{
    /// <summary>Tells whether locked rooms stop a move, and tells the user. The user can unlock them, which is an undo step of its own.</summary>
    /// <param name="rooms">The rooms to move.</param>
    /// <param name="ask">Asks the user the question to unlock the rooms.</param>
    /// <returns><see langword="true"/> when locked rooms stop the move; <see langword="false"/> also after the user chose to unlock them.</returns>
    public bool StopMove(IReadOnlyCollection<Room> rooms, Func<string, MessageBoxOutcome> ask)
    {
        if (rooms.All(static room => !room.Properties.Locked))
            return false;

        string locked = "Locked rooms: " + string.Join(" ,", rooms.Where(static room => room.Properties.Locked).Select(static room => room.Name));

        if (settings.Get(InterfaceSettings.OnlyShowSmallMessageWhenRoomIsLocked))
        {
            notifications.NotifyOrClear("Can't move rooms because some rooms are locked.\n" + locked, PopupType.Info);
            return true;
        }

        if (ask("Can't move rooms because some rooms are locked. Unlock and continue?\n" + locked) != MessageBoxOutcome.Yes)
            return true;

        Unlock(rooms);

        return false;
    }

    /// <summary>Unlocks the rooms that are locked, as one undo step.</summary>
    /// <param name="rooms">The rooms.</param>
    public void Unlock(IEnumerable<Room> rooms)
    {
        List<Room> locked = [.. rooms.Where(static room => room.Properties.Locked)];

        if (locked.Count == 0)
            return;

        history.PushRoomPropertiesChanged(locked);

        foreach (Room room in locked)
        {
            room.Properties.Locked = false;
            document.AnnounceRoomPropertiesChange(room);
        }
    }
}
