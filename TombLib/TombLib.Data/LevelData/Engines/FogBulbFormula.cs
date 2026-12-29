#nullable enable

namespace TombLib.LevelData.Engines;

/// <summary>How a game draws the fog of a fog bulb.</summary>
public enum FogBulbFormula
{
    /// <summary>The engine has no fog bulbs.</summary>
    None,

    /// <summary>
    /// TR4: the fog is thickest on the line from the camera to the center of the bulb and gets thinner with the square of the distance to that line. The picture fades to the fog color of the
    /// script. Faces that add their texture stay as they are.
    /// </summary>
    FadesAroundLineOfSight,

    /// <summary>TR5: the longer the line of sight is inside the bulb, the more it takes from the light and adds in the color of the bulb.</summary>
    AddsAlongLineOfSight,

    /// <summary>Tomb Engine: as <see cref="AddsAlongLineOfSight"/>, but faces that add their texture get the color only as far as they are bright, and the horizon has the fog too.</summary>
    AddsAlongLineOfSightByBrightness
}
