#nullable enable

namespace TombEditor.Commands.FlipMaps;

/// <summary>
/// The ids of the cores of the FlipMaps command group: the flip groups (flip maps) of a level, the room pairs of each group and the triggers that turn a group on and off. A flip room is shown with
/// <c>rooms.switch-flip</c>; the triggers are added with <c>triggers.add</c> (target type flipMap, flipOn or flipOff, the target is the group).
/// </summary>
public static class FlipMapsCommandIds
{
    /// <summary>Lists the flip groups with their room pairs and triggers (<see cref="FlipMapListArguments"/>, answering <see cref="FlipMapListResult"/>).</summary>
    public const string List = "flipMaps.list";

    /// <summary>Gives a room a flip room in a group (<see cref="AddFlipRoomArguments"/>, answering <see cref="FlipRoomResult"/>).</summary>
    public const string AddRoom = "flipMaps.add-room";

    /// <summary>Deletes the flip room of a room (<see cref="RemoveFlipRoomArguments"/>, answering <see cref="RemoveFlipRoomResult"/>).</summary>
    public const string RemoveRoom = "flipMaps.remove-room";

    /// <summary>Moves a room pair to another group (<see cref="SetFlipGroupArguments"/>, answering <see cref="FlipRoomResult"/>).</summary>
    public const string SetGroup = "flipMaps.set-group";
}
