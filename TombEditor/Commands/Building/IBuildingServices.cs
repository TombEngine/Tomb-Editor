#nullable enable

namespace TombEditor.Commands.Building;

/// <summary>
/// The cores of the building blocks. Each one plans the block over the level first (<c>TombLib.LevelData.Building</c>), checking its arguments against the
/// movement limits of Lara and the rooms it touches, and refuses with the reason before anything changes; then it runs the editor operations of the low-level
/// commands, which the command run records as one undo step named after the command, and answers what it built.
/// </summary>
/// <remarks>
/// A core throws <see cref="Nickelony.Toolkit.Commands.CommandInvalidArgumentsException"/> for an argument that names nothing (a room that does not exist, an area
/// outside its room) or is out of range, and <see cref="CommandRefusedException"/> when the level cannot take the block. None reads or changes the selection of
/// the user.
/// </remarks>
public interface IBuildingServices
{
    /// <summary>Carves a corridor room between two rooms that face each other across a gap.</summary>
    /// <param name="arguments">The arguments.</param>
    /// <returns>The corridor and its portals.</returns>
    CorridorAnswer Corridor(CorridorArguments arguments);

    /// <summary>Joins two rooms that touch with a portal.</summary>
    /// <param name="arguments">The arguments.</param>
    /// <returns>The portal on both sides.</returns>
    ConnectRoomsAnswer ConnectRooms(ConnectRoomsArguments arguments);

    /// <summary>Places a door with what opens it.</summary>
    /// <param name="arguments">The arguments.</param>
    /// <returns>The door, the opener and the triggers.</returns>
    DoorAnswer Door(DoorArguments arguments);

    /// <summary>Makes stairs.</summary>
    /// <param name="arguments">The arguments.</param>
    /// <returns>The stairs.</returns>
    RampAnswer Stairs(StairsArguments arguments);

    /// <summary>Makes a slope.</summary>
    /// <param name="arguments">The arguments.</param>
    /// <returns>The slope.</returns>
    RampAnswer Slope(SlopeArguments arguments);

    /// <summary>Sinks an area into a pit.</summary>
    /// <param name="arguments">The arguments.</param>
    /// <returns>The pit.</returns>
    PitAnswer Pit(PitArguments arguments);

    /// <summary>Raises an area into a ledge.</summary>
    /// <param name="arguments">The arguments.</param>
    /// <returns>The ledge.</returns>
    LedgeAnswer Ledge(LedgeArguments arguments);
}
