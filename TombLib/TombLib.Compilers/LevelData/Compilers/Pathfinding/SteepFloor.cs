#nullable enable

namespace TombLib.LevelData.Compilers.Pathfinding;

/// <summary>What a floor too steep to walk on makes of its sector.</summary>
public enum SteepFloor
{
    /// <summary>Nothing: the sector is read like a flat one.</summary>
    Walkable,

    /// <summary>The box of the sector is marked as a slope.</summary>
    Slope,

    /// <summary>The sector is in no box.</summary>
    NoFloor
}
