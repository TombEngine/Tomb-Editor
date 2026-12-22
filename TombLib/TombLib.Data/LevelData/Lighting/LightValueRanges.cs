#nullable enable

namespace TombLib.LevelData.Lighting;

/// <summary>
/// The ranges of the values of a light and of the ambient light of a room that the lighting commands accept. They are chosen to match the limits of the fields of the lighting panel and of the
/// color pickers, which state their own limits.
/// </summary>
public static class LightValueRanges
{
    /// <summary>The largest component of a light color or an ambient light: 1 is normal brightness and 2 the brightest that the classic engines show.</summary>
    public const float MaxColor = 2.0f;

    /// <summary>The lowest intensity; a negative intensity darkens.</summary>
    public const float MinIntensity = -128.0f;

    /// <summary>The highest intensity.</summary>
    public const float MaxIntensity = 128.0f;

    /// <summary>The largest inner or outer range, in sectors.</summary>
    public const float MaxRange = 256.0f;

    /// <summary>The largest inner or outer angle of a spot light, in degrees.</summary>
    public const float MaxConeAngle = 180.0f;

    /// <summary>The lowest tilt of a direction, in degrees: straight down.</summary>
    public const float MinTilt = -90.0f;

    /// <summary>The highest tilt of a direction, in degrees: straight up.</summary>
    public const float MaxTilt = 90.0f;
}
