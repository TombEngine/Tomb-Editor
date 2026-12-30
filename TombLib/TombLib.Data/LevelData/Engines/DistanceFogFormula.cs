#nullable enable

namespace TombLib.LevelData.Engines;

/// <summary>How the picture of a game fades into the distance.</summary>
public enum DistanceFogFormula
{
    /// <summary>Not known, so that no fog is shown.</summary>
    None,

    /// <summary>TR1 and TR2: the light gets lower with the depth, so that a face of the light 1.0 is black after four sectors of fog and a brighter one later.</summary>
    LowersLightByDepth,

    /// <summary>TR3 and TR4: the picture fades to the fog color with the depth, which is measured straight ahead.</summary>
    FadesByDepth,

    /// <summary>TRX: the picture fades to the fog color with the distance from the camera.</summary>
    FadesByDistance,

    /// <summary>Tomb Engine: as <see cref="FadesByDistance"/>, but faces that add their texture get the fog color as far as they are bright.</summary>
    FadesByDistanceAndBrightness
}
