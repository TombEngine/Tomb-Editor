#nullable enable

using Nickelony.Toolkit.MessageBox;
using System.Collections.Generic;
using System.Linq;
using TombEditor.Modes;
using TombEditor.Notifications;
using TombEditor.Rooms;
using TombEditor.Selection;
using TombEditor.Sessions;
using TombLib.LevelData;
using TombLib.Services;
using TombLib.Utils;
using TombLib.Workbench.Commands;
using TombLib.WPF;

namespace TombEditor.Commands;

/// <summary>The bodies of the interactive commands that ask the user before they delete, turn, mirror or merge rooms. Their entries in the command table are in <see cref="RoomInteractiveCommands"/>.</summary>
/// <param name="session">The session of the level.</param>
/// <param name="selection">The selection of the user.</param>
/// <param name="modes">The mode, the tool and the action of the editor.</param>
/// <param name="notifications">Shows messages to the user.</param>
/// <param name="deletion">Deletes rooms.</param>
/// <param name="flipRooms">Makes and deletes flip rooms.</param>
/// <param name="transforms">Turns and mirrors rooms.</param>
/// <param name="merging">Merges rooms.</param>
internal sealed class RoomStructureCommands(
    LevelSession session,
    ISelectionService selection,
    IModeService modes,
    INotificationService notifications,
    RoomDeletion deletion,
    FlipRooms flipRooms,
    RoomTransforms transforms,
    RoomMerging merging)
{
    /// <summary>
    /// Deletes the selected rooms in the 2D map, or the selected room in the other modes, after a question.
    /// </summary>
    /// <param name="owner">The window that asks.</param>
    /// <returns><see langword="false"/> when it did nothing.</returns>
    public bool DeleteSelected(IWindowOwner? owner)
    {
        if (modes.Mode == EditorMode.Map2D)
            return Delete(selection.Rooms, owner);

        return selection.Room is { } room && Delete([room], owner);
    }

    /// <summary>Deletes rooms after a question that says how many triggers go with them.</summary>
    /// <param name="rooms">The rooms.</param>
    /// <param name="owner">The window that asks, or <see langword="null"/> to delete without a question.</param>
    /// <returns><see langword="false"/> when it did nothing.</returns>
    public bool Delete(IReadOnlyCollection<Room> rooms, IWindowOwner? owner)
        => deletion.Delete(rooms, confirm: owner is null ? null
            : question => UserDialogs.Show(owner, question, "Delete rooms?", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) == MessageBoxOutcome.Yes);

    /// <summary>Deletes the flip room of a room after a question that says how many triggers go with it.</summary>
    /// <param name="room">The room, or its flip room.</param>
    /// <param name="owner">The window that asks.</param>
    public void DeleteFlipRoom(Room room, IWindowOwner? owner)
    {
        if (UserDialogs.Show(owner, DeletionNotice.FlipRoomQuestion(session.Level, room.AlternateBaseRoom ?? room),
            "Delete flipped room", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) == MessageBoxOutcome.Yes)
        {
            flipRooms.Delete(room);
        }
    }

    /// <summary>Turns or mirrors the selected rooms and selects the new ones, after a question when portals lead to other rooms.</summary>
    /// <param name="transformation">The turn or the mirror.</param>
    /// <param name="owner">The window that asks.</param>
    /// <param name="removePortals">The answer of an extension, or <see langword="null"/> to ask the user.</param>
    /// <returns>How it ended.</returns>
    public CommandEnd Transform(RectTransformation transformation, IWindowOwner? owner, bool? removePortals = null)
    {
        bool isDone = transforms.Transform(selection.Rooms, transformation, portals => removePortals ?? UserDialogs.Show(
            owner,
            "The rooms can't have portals to the outside. Do you want to continue by removing all portals to the outside?  Portals to remove: " +
                string.Join("\n", portals.Where(static portal => portal.Room.AlternateBaseRoom is null)), // A flip room has the same portals.
            "Outside portals", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) == MessageBoxOutcome.Yes) is not null;

        return removePortals is null || isDone ? CommandEnd.FromWindow(isDone) : CommandEnd.NotPossible("The rooms have portals to other rooms.");
    }

    /// <summary>Merges the selected rooms side by side (<see cref="Merge"/>).</summary>
    /// <param name="owner">The window that asks.</param>
    /// <param name="values">The answers of an extension, or <see langword="null"/> to ask the user.</param>
    /// <returns>How it ended.</returns>
    public CommandEnd MergeSelected(IWindowOwner? owner, InteractiveCommandValues? values = null)
        => Merge(selection.Rooms, owner, values);

    /// <summary>Merges rooms side by side, after a question when they overlap and another when the merged room is bigger than the engine allows.</summary>
    /// <param name="rooms">The rooms.</param>
    /// <param name="owner">The window that asks.</param>
    /// <param name="values">The answers of an extension, or <see langword="null"/> to ask the user.</param>
    /// <returns>How it ended.</returns>
    public CommandEnd Merge(IReadOnlyCollection<Room> rooms, IWindowOwner? owner, InteractiveCommandValues? values = null)
    {
        Room? merged = null;
        string? refusal = null;

        CommandEnd end = CommandRefusedException.Run(notifications, () => merged = merging.Merge(
            rooms,
            priority => values?.Overlap is { } goesOn ? Answer(goesOn, "The rooms overlap: " + string.Join(", ", priority.Select(static room => room.Name)) + ".") : UserDialogs.Show(
                owner,
                "The selected rooms overlap horizontally. To resolve the conflict manually, put down walls on the overlapped sectors. " +
                    "You can continue anyway, the rooms are then taken in this priority: " + string.Join(", ", priority.Select(static room => room.Name)),
                "Rooms are overlapping", MessageBoxButtons.OKCancel, MessageBoxIcon.Information) == MessageBoxOutcome.OK,
            (size, limit) => values?.Oversize is { } goesOn ? Answer(goesOn, $"The merged room would have {size.X} by {size.Y} sectors, and the engine allows {limit} by {limit}.") : UserDialogs.Show(
                owner,
                $"After merging all rooms, the new room will have size {size.X} by {size.Y}. It is bigger than {limit} by {limit} which is maximum size for the engine. " +
                    "You can continue anyway, but in game there will be issues with rendering. Are you sure?",
                "Room too big", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) == MessageBoxOutcome.Yes));

        if (!end.IsDone || merged is not null)
            return end;

        return refusal is null ? CommandEnd.Cancelled : CommandEnd.NotPossible(refusal);

        bool Answer(bool goesOn, string reason)
        {
            if (!goesOn)
                refusal = reason;

            return goesOn;
        }
    }
}
