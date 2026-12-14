#nullable enable

using TombLib.LevelData;

namespace TombEditor.Commands;

/// <summary>
/// The cores of the Rooms commands: each one works on rooms that are named by their slot in <c>Level.Rooms</c>, with explicit arguments. A core reads no selection (but for the commands that
/// are about the selection itself), shows no dialog and no toast, and pushes the undo instances that the legacy command pushed.
/// </summary>
/// <remarks>
/// A core throws <see cref="Nickelony.Toolkit.Commands.CommandInvalidArgumentsException"/> for a slot that holds no room, an area that is not inside the room or an argument out of range, and
/// <see cref="CommandRefusedException"/> for a state that cannot take the change (a locked room, a feature that the game version lacks, a level that has no free slot). The legacy wrapper
/// of the command turns the refusal into the toast that the old command showed.
/// </remarks>
public interface IRoomServices
{
    /// <summary>Gets the slot of a room in the level.</summary>
    /// <param name="room">The room, which must be a room of the level.</param>
    /// <returns>The slot.</returns>
    int GetSlot(Room room);

    /// <summary>Adds a new room in a free slot, and selects it.</summary>
    /// <param name="arguments">The arguments.</param>
    RoomResult Add(AddRoomArguments arguments);

    /// <summary>Deletes rooms with their flip rooms, and the triggers that point at them.</summary>
    /// <param name="arguments">The arguments.</param>
    DeleteRoomsResult Delete(DeleteRoomsArguments arguments);

    /// <summary>Copies a room into a free slot, and selects the copy.</summary>
    /// <param name="arguments">The arguments.</param>
    RoomResult Duplicate(RoomArguments arguments);

    /// <summary>Moves rooms, with their flip rooms.</summary>
    /// <param name="arguments">The arguments.</param>
    RoomsResult Move(MoveRoomsArguments arguments);

    /// <summary>Rotates or mirrors rooms together, and selects them.</summary>
    /// <param name="arguments">The arguments.</param>
    RoomsResult Transform(TransformRoomsArguments arguments);

    /// <summary>Merges rooms side by side into the first one.</summary>
    /// <param name="arguments">The arguments.</param>
    RoomResult Merge(MergeRoomsArguments arguments);

    /// <summary>Splits an area off a room into a new room.</summary>
    /// <param name="arguments">The arguments.</param>
    RoomResult Split(SplitRoomArguments arguments);

    /// <summary>Crops a room to an area.</summary>
    /// <param name="arguments">The arguments.</param>
    RoomResult Crop(CropRoomArguments arguments);

    /// <summary>Creates a room next to a room, connected by a portal.</summary>
    /// <param name="arguments">The arguments.</param>
    RoomResult CreateAdjoining(CreateAdjoiningRoomArguments arguments);

    /// <summary>Sets or toggles a flag of a room.</summary>
    /// <param name="arguments">The arguments.</param>
    RoomFlagResult SetFlag(SetRoomFlagArguments arguments);

    /// <summary>Renames a room.</summary>
    /// <param name="arguments">The arguments.</param>
    RoomResult Rename(RenameRoomArguments arguments);

    /// <summary>Selects the rooms that are connected to rooms.</summary>
    /// <param name="arguments">The arguments.</param>
    RoomsResult SelectConnected(RoomsArguments arguments);

    /// <summary>Selects the rooms of a kind; the selection stays as it is when there are none.</summary>
    /// <param name="arguments">The arguments.</param>
    RoomsResult SelectWhere(SelectRoomsWhereArguments arguments);

    /// <summary>Selects the rooms that have tags; the selection stays as it is when there are none.</summary>
    /// <param name="arguments">The arguments.</param>
    RoomsResult SelectByTags(SelectRoomsByTagsArguments arguments);

    /// <summary>Selects the room that was selected before the current one.</summary>
    RoomResult SelectPrevious();

    /// <summary>Selects the flip room of a room, or the base room of a flip room; nothing changes for a room that has no flip room.</summary>
    /// <param name="arguments">The arguments.</param>
    RoomResult SwitchFlip(RoomArguments arguments);
}
