#nullable enable

namespace TombEditor.Commands.FlipMaps;

/// <summary>
/// The cores of the FlipMaps command group. Each edit is one undo step of the editor and shows nothing. The edits leave the selection of the user alone, except that deleting a flip room that the
/// user has open opens its base room, as the editor does.
/// </summary>
public interface IFlipMapServices
{
    /// <summary>Lists the flip groups.</summary>
    /// <param name="arguments">The arguments.</param>
    /// <returns>A page of the groups.</returns>
    FlipMapListResult List(FlipMapListArguments arguments);

    /// <summary>Gives a room a flip room.</summary>
    /// <param name="arguments">The arguments.</param>
    /// <returns>The new pair.</returns>
    FlipRoomResult AddRoom(AddFlipRoomArguments arguments);

    /// <summary>Deletes the flip room of a room.</summary>
    /// <param name="arguments">The arguments.</param>
    /// <returns>What was deleted.</returns>
    RemoveFlipRoomResult RemoveRoom(RemoveFlipRoomArguments arguments);

    /// <summary>Moves a room pair to another group.</summary>
    /// <param name="arguments">The arguments.</param>
    /// <returns>The pair after the change.</returns>
    FlipRoomResult SetGroup(SetFlipGroupArguments arguments);
}
