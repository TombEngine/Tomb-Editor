#nullable enable

using System;
using System.Numerics;

namespace TombLib.Wad.ModelEditing;

/// <summary>The rules for factors along the three axes of a model.</summary>
public static class ScaleFactors
{
    // A product with a factor and with its inverse misses the number by up to three halves of the precision of a float, and factors that were multiplied many times by more.
    private const float NumberTolerance = 1.0f / (1 << 22);
    private const float FactorTolerance = 1.0f / (1 << 19);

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

    /// <summary>
    /// Gets the whole numbers that coordinates stand for when they are as near to them as the rounding of a scale and of the way back leaves them. The older games store whole units, so a way back
    /// to the original size gives their models exactly.
    /// </summary>
    /// <param name="value">The coordinates.</param>
    /// <returns>The coordinates, of which those far from a whole number stay as they are.</returns>
    public static Vector3 RemoveRounding(Vector3 value)
        => new(RemoveRounding(value.X), RemoveRounding(value.Y), RemoveRounding(value.Z));

    /// <summary>Multiplies the factors of two resizes that follow one another.</summary>
    /// <param name="first">The factors of the first one.</param>
    /// <param name="second">The factors of the second one.</param>
    /// <returns>The factors of both. A factor that misses 1 only by rounding, as 3 and a third do, is 1.</returns>
    public static Vector3 Combine(Vector3 first, Vector3 second)
    {
        var factors = first * second;

        for (int axis = 0; axis < 3; axis++)
        {
            if (MathF.Abs(factors[axis] - 1.0f) <= FactorTolerance)
                factors[axis] = 1.0f;
        }

        return factors;
    }

    private static float RemoveRounding(float value)
    {
        float whole = MathF.Round(value);

        return MathF.Abs(value - whole) <= MathF.Abs(value) * NumberTolerance ? whole : value;
    }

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
