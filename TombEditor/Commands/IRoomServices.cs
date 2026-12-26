#nullable enable

using TombLib.LevelData;

namespace TombEditor.Commands;

/// <summary>
/// The cores of the Rooms commands: each one works on rooms that are named by their slot in <c>Level.Rooms</c>, with explicit arguments. A core reads no selection (but for the commands that
/// are about the selection itself), shows no dialog and no toast, and pushes the undo instances that the interactive command pushed.
/// </summary>
/// <remarks>
/// <para>
/// A core throws <see cref="Nickelony.Toolkit.Commands.CommandInvalidArgumentsException"/> for a slot that holds no room, an area that is not inside the room or an argument out of range, and
/// <see cref="CommandRefusedException"/> for a state that cannot take the change (a locked room, a feature that the game version lacks, a level that has no free slot). The interactive wrapper
/// of the command turns the refusal into the toast that the old command showed.
/// </para>
/// <para>
/// <b>What a core does beyond the rooms that it is given.</b> The cores do what the commands of the menu do, so some of them reach further than their arguments:
/// </para>
/// <list type="bullet">
/// <item><description>When the service selects results (the one that the commands of the user run on), <see cref="Add"/> and <see cref="Duplicate"/> select the new room, and so does <see cref="CreateAdjoining"/> when the room that it is given is the selected room (or its flip room). The service of the agent leaves the selection alone and answers the slot.</description></item>
/// <item><description><see cref="Delete"/> removes the triggers in other rooms that point at the rooms, moves the selection to the previous room or to the first room that is left, and rebuilds the rooms that the deleted rooms were connected to.</description></item>
/// <item><description><see cref="Transform"/> makes new rooms in the same slots. The service that selects results selects them and resets the camera; the service of the agent leaves the selection and the camera alone, except that a selected room that was transformed is swapped for its new room in the selection (a fix-up, because the old room is gone).</description></item>
/// <item><description><see cref="Merge"/> empties the slots of the rooms that were merged into the first one, with the slots of their flip rooms.</description></item>
/// <item><description><see cref="Split"/> also splits the flip room, which takes a second slot (its slot is in the answer), and clears the selection of sectors when the room is the selected one.</description></item>
/// <item><description><see cref="Crop"/> moves or clears the selection of sectors of the room, and <see cref="Move"/> rebuilds the rooms that are connected to the rooms that move vertically.</description></item>
/// <item><description><see cref="SelectConnected"/>, <see cref="SelectWhere"/>, <see cref="SelectByTags"/>, <see cref="SelectPrevious"/> and <see cref="SwitchFlip"/> only change the selection of the editor (and may reset the camera). They are no step of the undo history.</description></item>
/// </list>
/// <para>
/// A slot is free again after a delete or a merge, and <see cref="Add"/>, <see cref="Duplicate"/>, <see cref="Split"/> and <see cref="CreateAdjoining"/> take the first free slot. An address that was
/// read before such a command can name another room afterwards, so an agent reads the answers again.
/// </para>
/// <para>
/// Every command that makes a room is refused as unavailable when the level has no free slot, before it changes anything.
/// </para>
/// </remarks>
public interface IRoomServices
{
    /// <summary>Gets the slot of a room in the level.</summary>
    /// <param name="room">The room, which must be a room of the level.</param>
    /// <returns>The slot.</returns>
    int GetSlot(Room room);

    /// <summary>Lists every room of the level with its slot, name, position, size, flags, flip relation and tags. A read-back that changes nothing.</summary>
    /// <returns>The rooms, in the order of the slots.</returns>
    RoomListResult List();

    /// <summary>Reads one room in full: what <see cref="List"/> gives for it, its type, ambient light and effects, its height range and its portals. A read-back that changes nothing.</summary>
    /// <param name="arguments">The arguments.</param>
    /// <returns>The room.</returns>
    RoomDetailsResult Get(RoomArguments arguments);

    /// <summary>Adds a new room in a free slot, and selects it when the service selects results.</summary>
    /// <param name="arguments">The arguments.</param>
    RoomResult Add(AddRoomArguments arguments);

    /// <summary>Deletes rooms with their flip rooms, and the triggers that point at them.</summary>
    /// <param name="arguments">The arguments.</param>
    DeleteRoomsResult Delete(DeleteRoomsArguments arguments);

    /// <summary>Copies a room into a free slot, and selects the copy when the service selects results.</summary>
    /// <param name="arguments">The arguments.</param>
    RoomResult Duplicate(RoomArguments arguments);

    /// <summary>Moves rooms, with their flip rooms.</summary>
    /// <param name="arguments">The arguments.</param>
    RoomsResult Move(MoveRoomsArguments arguments);

    /// <summary>Rotates or mirrors rooms together, and selects them when the service selects results (see the remarks for what the service of the agent does).</summary>
    /// <param name="arguments">The arguments.</param>
    RoomsResult Transform(TransformRoomsArguments arguments);

    /// <summary>Merges rooms side by side into the first one.</summary>
    /// <param name="arguments">The arguments.</param>
    RoomResult Merge(MergeRoomsArguments arguments);

    /// <summary>Splits an area off a room into a new room, and a flip room off its flip room.</summary>
    /// <param name="arguments">The arguments.</param>
    SplitRoomResult Split(SplitRoomArguments arguments);

    /// <summary>Crops a room to an area.</summary>
    /// <param name="arguments">The arguments.</param>
    RoomResult Crop(CropRoomArguments arguments);

    /// <summary>Grows or shrinks each side of a room, as the Resize room window does.</summary>
    /// <param name="arguments">The arguments.</param>
    RoomResizeResult Resize(ResizeRoomArguments arguments);

    /// <summary>Creates a room next to a room, connected by a portal.</summary>
    /// <param name="arguments">The arguments.</param>
    RoomResult CreateAdjoining(CreateAdjoiningRoomArguments arguments);

    /// <summary>Sets or toggles a flag of a room.</summary>
    /// <param name="arguments">The arguments.</param>
    RoomFlagResult SetFlag(SetRoomFlagArguments arguments);

    /// <summary>Changes the environment of a room: its type and type strength, light effect and effect strength, light interpolation, reverb and tags, with the checks of the room options panel for the game version.</summary>
    /// <param name="arguments">The arguments; a value that is left out stays as it is.</param>
    /// <returns>The room after the edit and the values that changed.</returns>
    RoomEditResult Edit(EditRoomArguments arguments);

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
