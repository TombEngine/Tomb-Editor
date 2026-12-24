using System;
using System.Numerics;

namespace TombEditor.Objects;

/// <summary>The rules for the scale and the size that a dragged object gets.</summary>
public static class ObjectSizes
{
    // The smallest scale, and the smallest edge of a box.
    private const float Minimum = 1 / 64.0f;

    private const float MaximumScale = 128.0f;

    /// <summary>Rounds a scale to a power of a base and keeps it in its limits.</summary>
    /// <param name="scale">The scale.</param>
    /// <param name="powersOf">The base, or 0 to keep the scale as it is.</param>
    /// <returns>The scale that an object can have.</returns>
    public static float LimitScale(float scale, double powersOf)
    {
        if (powersOf != 0.0)
        {
            double logBase = Math.Log(powersOf);

            scale = (float)Math.Exp(Math.Round(Math.Log(scale) / logBase) * logBase);
        }

        return scale < Minimum ? Minimum : scale > MaximumScale ? MaximumScale : scale;
    }

    /// <summary>Rounds the edges of a box to a step and keeps each above zero.</summary>
    /// <param name="size">The length of the edges.</param>
    /// <param name="step">The step; one below 1 counts as 1.</param>
    /// <returns>The size that a box can have.</returns>
    public static Vector3 LimitSize(Vector3 size, double step)
    {
        step = step < 1.0 ? 1.0 : step;

        return new(LimitEdge(size.X, step), LimitEdge(size.Y, step), LimitEdge(size.Z, step));
    }

    private static float LimitEdge(float edge, double step)
        => (float)Math.Clamp(Math.Round(edge / step) * step, Minimum, float.MaxValue);
}
