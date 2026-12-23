#nullable enable

namespace TombEditor.Commands.Building;

/// <summary>
/// The ids of the building blocks: higher-level Actions that an agent reaches for often, each one undo step made of the editor operations that the low-level
/// commands run (new rooms and portals, floor heights, objects and triggers), with its arguments checked against the movement limits of Lara first.
/// </summary>
public static class BuildingCommandIds
{
    /// <summary>Carves a straight corridor room between two rooms that face each other across a gap, joined to both by portals (<see cref="CorridorArguments"/>).</summary>
    public const string Corridor = "build.corridor";

    /// <summary>Joins two rooms that touch with a portal where they touch (<see cref="ConnectRoomsArguments"/>).</summary>
    public const string ConnectRooms = "build.connect-rooms";

    /// <summary>Places a door with the trigger that opens it: a trigger area, a switch or a key hole (<see cref="DoorArguments"/>).</summary>
    public const string Door = "build.door";

    /// <summary>Makes stairs of a given rise in an area of a room (<see cref="StairsArguments"/>).</summary>
    public const string Stairs = "build.stairs";

    /// <summary>Makes a slope of a given rise in an area of a room, walkable or one that Lara slides on (<see cref="SlopeArguments"/>).</summary>
    public const string Slope = "build.slope";

    /// <summary>Sinks an area of a room into a pit of a given depth (<see cref="PitArguments"/>).</summary>
    public const string Pit = "build.pit";

    /// <summary>Raises an area of a room into a ledge of a given height (<see cref="LedgeArguments"/>).</summary>
    public const string Ledge = "build.ledge";
}
