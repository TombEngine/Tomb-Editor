#nullable enable

namespace TombEditor.Commands;

/// <summary>
/// The ids of the Action cores of the Rooms commands. The interactive commands keep their interactive ids (the names in <see cref="CommandHandler"/>), so these are the ids that an agent runs, with
/// explicit arguments (the records of RoomCommandArguments.cs). Rooms are addressed by their slot in <c>Level.Rooms</c>.
/// </summary>
public static class RoomCommandIds
{
    /// <summary>Lists the rooms of the level with their slots (a Query without arguments, answering <see cref="RoomListResult"/>).</summary>
    public const string List = "rooms.list";

    /// <summary>Reads one room in full: its environment, its height range and its portals (a Query, <see cref="RoomArguments"/>, answering <see cref="RoomDetailsResult"/>).</summary>
    public const string Get = "rooms.get";

    /// <summary>Adds a new room in a free slot (<see cref="AddRoomArguments"/>).</summary>
    public const string Add = "rooms.add";

    /// <summary>Deletes rooms with their flip rooms (<see cref="DeleteRoomsArguments"/>).</summary>
    public const string Delete = "rooms.delete";

    /// <summary>Copies a room (<see cref="RoomArguments"/>).</summary>
    public const string Duplicate = "rooms.duplicate";

    /// <summary>Moves rooms (<see cref="MoveRoomsArguments"/>).</summary>
    public const string Move = "rooms.move";

    /// <summary>Rotates or mirrors rooms (<see cref="TransformRoomsArguments"/>).</summary>
    public const string Transform = "rooms.transform";

    /// <summary>Merges rooms side by side into one (<see cref="MergeRoomsArguments"/>).</summary>
    public const string Merge = "rooms.merge";

    /// <summary>Splits an area off a room (<see cref="SplitRoomArguments"/>).</summary>
    public const string Split = "rooms.split";

    /// <summary>Crops a room to an area (<see cref="CropRoomArguments"/>).</summary>
    public const string Crop = "rooms.crop";

    /// <summary>Grows or shrinks each side of a room, as the Resize room window does (<see cref="ResizeRoomArguments"/>, answering <see cref="RoomResizeResult"/>).</summary>
    public const string Resize = "rooms.resize";

    /// <summary>Creates a room next to a room (<see cref="CreateAdjoiningRoomArguments"/>).</summary>
    public const string CreateAdjoining = "rooms.create-adjoining";

    /// <summary>Sets or toggles a flag of a room (<see cref="SetRoomFlagArguments"/>).</summary>
    public const string SetFlag = "rooms.set-flag";

    /// <summary>Changes the type, the light effect, the light interpolation, the reverb and the tags of a room (<see cref="EditRoomArguments"/>, answering <see cref="RoomEditResult"/>).</summary>
    public const string Edit = "rooms.edit";

    /// <summary>Renames a room (<see cref="RenameRoomArguments"/>).</summary>
    public const string Rename = "rooms.rename";

    /// <summary>Selects the rooms that are connected to rooms (<see cref="RoomsArguments"/>).</summary>
    public const string SelectConnected = "rooms.select-connected";

    /// <summary>Selects the rooms of a kind (<see cref="SelectRoomsWhereArguments"/>).</summary>
    public const string SelectWhere = "rooms.select-where";

    /// <summary>Selects the rooms that have tags (<see cref="SelectRoomsByTagsArguments"/>).</summary>
    public const string SelectByTags = "rooms.select-by-tags";

    /// <summary>Selects the room that was selected before (no arguments).</summary>
    public const string SelectPrevious = "rooms.select-previous";

    /// <summary>Selects the flip room of a room, or the base room of a flip room (<see cref="RoomArguments"/>).</summary>
    public const string SwitchFlip = "rooms.switch-flip";
}
