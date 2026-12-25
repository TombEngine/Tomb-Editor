#nullable enable

using Nickelony.Toolkit.Commands;
using System.Collections.Generic;
using System.Linq;
using TombEditor.Commands.Objects;
using TombEditor.Documents;
using TombEditor.Rooms;
using TombEditor.Sessions;
using TombLib.LevelData;
using TombLib.Utils;

namespace TombEditor.Commands.FlipMaps;

/// <summary>
/// The cores of the FlipMaps command group (see <see cref="IFlipMapServices"/>). The service belongs to one level session.
/// </summary>
/// <param name="session">The session of the level.</param>
/// <param name="history">The undo history of the level.</param>
/// <param name="document">Announces the changes of the level.</param>
/// <param name="flipRooms">Makes and deletes flip rooms.</param>
public sealed class FlipMapServices(LevelSession session, EditorUndoManager history, ILevelDocument document, FlipRooms flipRooms) : IFlipMapServices
{
    private Level Level
        => session.Level;

    /// <inheritdoc />
    public FlipMapListResult List(FlipMapListArguments arguments)
    {
        Level level = Level;
        int maxGroup = level.Settings.Engine.Rooms.MaxFlipGroup(level.Settings);
        var book = new ObjectAddressBook(level);

        List<FlipPairInfo> pairs = [.. level.ExistingRooms
            .Where(static room => room.AlternateRoom is not null && room.AlternateBaseRoom is null)
            .Select(room => Pair(level, room))];

        List<(int Group, TriggerEntry Entry)> triggers = [];

        foreach (TriggerInstance trigger in level.ExistingRooms.SelectMany(static room => room.Triggers))
        {
            if (trigger.TargetType is not (TriggerTargetType.FlipMap or TriggerTargetType.FlipOn or TriggerTargetType.FlipOff))
                continue;

            if (trigger.Target is TriggerParameterUshort { } target && book.Find(trigger) is { } entry)
                triggers.Add((target.Key, ObjectDetailsReader.TriggerEntryOf(entry, level, book)));
        }

        IEnumerable<int> used = pairs.Select(static pair => pair.Group).Concat(triggers.Select(static pair => pair.Group)).Distinct().Order();

        if (arguments.Group is { } only)
        {
            // A pair or a trigger can still have a group from another engine that is no longer offered.
            if (!used.Contains(only))
                CheckGroup(level, only);

            used = used.Where(group => group == only);
        }

        FlipGroupInfo[] groups = [.. used.Select(group => new FlipGroupInfo(
            group,
            [.. pairs.Where(pair => pair.Group == group)],
            [.. triggers.Where(pair => pair.Group == group).Select(static pair => pair.Entry)]))];

        (IReadOnlyList<FlipGroupInfo> page, int remaining) = AnswerPage.Take(groups, arguments.Offset, arguments.Limit);
        int freeSlots = level.Rooms.Count(static room => room is null);
        FlipMapListResult result = new(level.Settings.GameVersion, maxGroup, freeSlots, page, groups.Length, arguments.Offset, remaining, string.Empty);

        return result with { Fingerprint = QueryFingerprint.Of(result) };
    }

    /// <inheritdoc />
    public FlipRoomResult AddRoom(AddFlipRoomArguments arguments)
    {
        Level level = Level;
        Room room = RoomLookup.Get(level, arguments.Room);

        CheckGroup(level, arguments.Group);

        if (room.Alternated)
        {
            Room baseRoom = room.AlternateBaseRoom ?? room;

            throw new CommandRefusedException($"Room {arguments.Room} is already in the flip pair of room {RoomLookup.GetSlot(level, baseRoom)} in group {room.AlternateGroup}; flipMaps.set-group moves the pair to another group.", PopupType.Info);
        }

        if (level.Rooms.All(static slot => slot is not null))
            throw new CommandRefusedException("The level has no free room slot for the flip room; delete a room first.", PopupType.Warning);

        flipRooms.Make(room, (short)arguments.Group);

        return new FlipRoomResult(Pair(level, room), true);
    }

    /// <inheritdoc />
    public RemoveFlipRoomResult RemoveRoom(RemoveFlipRoomArguments arguments)
    {
        Level level = Level;
        Room room = RoomLookup.Get(level, arguments.Room);
        Room baseRoom = room.AlternateBaseRoom ?? room;

        if (baseRoom.AlternateRoom is not { } flipRoom)
            throw new CommandRefusedException($"Room {arguments.Room} has no flip room.", PopupType.Info);

        int flipSlot = RoomLookup.GetSlot(level, flipRoom);
        int group = baseRoom.AlternateGroup;
        int triggers = DeletionNotice.CountForRooms(level, [flipRoom]);

        flipRooms.Delete(baseRoom);

        return new RemoveFlipRoomResult(RoomLookup.GetSlot(level, baseRoom), flipSlot, group, triggers);
    }

    /// <inheritdoc />
    public FlipRoomResult SetGroup(SetFlipGroupArguments arguments)
    {
        Level level = Level;
        Room room = RoomLookup.Get(level, arguments.Room);

        CheckGroup(level, arguments.Group);

        if (!room.Alternated || room.AlternateOpposite is not { } opposite)
            throw new CommandRefusedException($"Room {arguments.Room} has no flip room; flipMaps.add-room gives it one.", PopupType.Info);

        Room baseRoom = room.AlternateBaseRoom ?? room;

        if (room.AlternateGroup == arguments.Group && opposite.AlternateGroup == arguments.Group)
            return new FlipRoomResult(Pair(level, baseRoom), false);

        // The room options panel changes the group of a pair in the same way.
        history.PushAlternateGroupChanged(room, opposite);

        room.AlternateGroup = (short)arguments.Group;
        opposite.AlternateGroup = (short)arguments.Group;

        document.AnnounceRoomPropertiesChange(room);
        document.AnnounceRoomPropertiesChange(opposite);

        return new FlipRoomResult(Pair(level, baseRoom), true);
    }

    private static void CheckGroup(Level level, int group)
    {
        int maxGroup = level.Settings.Engine.Rooms.MaxFlipGroup(level.Settings);

        if (group >= 0 && group <= maxGroup)
            return;

        throw new CommandInvalidArgumentsException(maxGroup == 0
            ? $"The flip group {group} is out of range: {level.Settings.GameVersion} flips all rooms with a flip room together, so give 0."
            : $"The flip group {group} is out of range; give from 0 to {maxGroup}.");
    }

    private static FlipPairInfo Pair(Level level, Room baseRoom)
    {
        Room flipRoom = baseRoom.AlternateRoom ?? baseRoom;

        return new FlipPairInfo(RoomLookup.GetSlot(level, baseRoom), baseRoom.Name, RoomLookup.GetSlot(level, flipRoom), flipRoom.Name, baseRoom.AlternateGroup);
    }
}
