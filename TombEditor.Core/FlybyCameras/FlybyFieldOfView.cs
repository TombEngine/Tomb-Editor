using System;
using TombLib;

namespace TombEditor.FlybyCameras;

/// <summary>
/// The field of view that a flyby camera may have, and the one that its preview shows, which has to be a valid projection.
/// </summary>
public static class FlybyFieldOfView
{
    /// <summary>The largest field of view of a flyby camera, in degrees.</summary>
    public const float MaxDegrees = 179.99f;

    /// <summary>The field of view that takes the place of one that is no finite number or too small for a preview, in degrees.</summary>
    public const float DefaultPreviewDegrees = 80.0f;

    /// <summary>The smallest field of view that a preview shows, in radians: a smaller one gives an invalid projection.</summary>
    public const float MinPreviewRadians = 0.01f;

    /// <summary>The largest field of view that a preview shows, in radians.</summary>
    public static readonly float MaxPreviewRadians = MathC.DegToRad(MaxDegrees);

    /// <summary>Limits the field of view of a flyby camera to the range that the level keeps.</summary>
    /// <param name="degrees">The field of view, in degrees.</param>
    /// <returns>The field of view in the range, in degrees.</returns>
    public static float ClampDegrees(float degrees)
    {
        if (!float.IsFinite(degrees))
            return DefaultPreviewDegrees;

        return Math.Clamp(degrees, 0.0f, MaxDegrees);
    }

    /// <summary>Limits the field of view of a preview to a valid projection. One that is no finite number or too small becomes <see cref="DefaultPreviewDegrees"/>.</summary>
    /// <param name="radians">The field of view, in radians.</param>
    /// <returns>The field of view of the projection, in radians.</returns>
    public static float ClampPreviewRadians(float radians)
    {
        if (!float.IsFinite(radians) || radians < MinPreviewRadians)
            return MathC.DegToRad(DefaultPreviewDegrees);

        return Math.Min(radians, MaxPreviewRadians);
    }
}
