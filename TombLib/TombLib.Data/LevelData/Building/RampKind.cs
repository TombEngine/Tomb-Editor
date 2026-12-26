#nullable enable

namespace TombLib.LevelData.Building;

/// <summary>The kind of floor that a ramp block makes.</summary>
public enum RampKind
{
    /// <summary>Flat steps, one row of sectors each, that Lara walks up.</summary>
    Stairs,

    /// <summary>An even slope that Lara walks up and down.</summary>
    Slope,

    /// <summary>An even slope steep enough that Lara slides down it.</summary>
    SlideSlope
}
