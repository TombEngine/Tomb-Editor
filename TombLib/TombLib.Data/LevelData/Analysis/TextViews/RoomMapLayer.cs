#nullable enable

namespace TombLib.LevelData.Analysis.TextViews;

/// <summary>A grid of the top-down text map of a room (<see cref="RoomTextMap"/>).</summary>
public enum RoomMapLayer
{
    /// <summary>The walls, the diagonal walls, the floor and the portals in the walls and the floor.</summary>
    Plan,

    /// <summary>The height and the shape of the floor of each sector, in clicks.</summary>
    Floor,

    /// <summary>The height and the shape of the ceiling of each sector, in clicks.</summary>
    Ceiling,

    /// <summary>The objects, by the sector they stand in.</summary>
    Objects,

    /// <summary>The triggers and the flags of the sectors: death, monkey swing, climbing, box and not walkable.</summary>
    Flags
}
