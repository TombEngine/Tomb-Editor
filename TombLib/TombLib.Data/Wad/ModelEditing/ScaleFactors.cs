#nullable enable

using System;
using System.Numerics;

namespace TombLib.Wad.ModelEditing;

/// <summary>The rules for factors along the three axes of a model.</summary>
public static class ScaleFactors
{
    /// <summary>Gets a value indicating whether factors are the same along all axes.</summary>
    /// <param name="factors">The factors.</param>
    /// <returns><see langword="true"/> when they keep the proportions.</returns>
    public static bool IsUniform(Vector3 factors)
        => factors.X == factors.Y && factors.Y == factors.Z;

    /// <summary>
    /// Gets the factor of what has only one size, such as the radius of a sphere or the range of a light: the one that changes a volume as much as the three factors do. The inverse factors take
    /// the size back.
    /// </summary>
    /// <param name="factors">The factors.</param>
    /// <returns>The factor.</returns>
    public static float GetMean(Vector3 factors)
        => IsUniform(factors) ? factors.X : MathF.Cbrt(factors.X * factors.Y * factors.Z);

    /// <summary>Changes the factor of one axis within limits.</summary>
    /// <param name="factors">The factors before.</param>
    /// <param name="axis">The index of the axis.</param>
    /// <param name="value">The new factor of the axis.</param>
    /// <param name="keepProportions">Whether the other factors change by the same ratio.</param>
    /// <param name="minimum">The smallest factor of an axis.</param>
    /// <param name="maximum">The largest factor of an axis.</param>
    /// <returns>The new factors. When the proportions stay, no factor passes a limit before another one does.</returns>
    public static Vector3 With(Vector3 factors, int axis, float value, bool keepProportions, float minimum, float maximum)
    {
        if (keepProportions && !IsUniform(factors))
        {
            float lowest = MathF.Min(factors.X, MathF.Min(factors.Y, factors.Z));
            float highest = MathF.Max(factors.X, MathF.Max(factors.Y, factors.Z));
            float ratio = MathF.Max(MathF.Min(value / factors[axis], maximum / highest), minimum / lowest);

            return factors * ratio;
        }

        value = Math.Clamp(value, minimum, maximum);

        if (keepProportions)
            return new Vector3(value);

        factors[axis] = value;

        return factors;
    }
}
