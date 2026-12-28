using System;

namespace TombEditor.Objects;

/// <summary>The rules for the scale and the size that a dragged object gets.</summary>
public static class ObjectSizes
{
    // The smallest scale.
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

    /// <summary>Makes an edge of a box longer or shorter by a dragged distance. The new edge is a whole number of steps, and it never gets shorter than one unless it was before.</summary>
    /// <param name="edge">The length of the edge at the start of the drag.</param>
    /// <param name="distance">How much longer the drag makes it, or shorter when it is negative.</param>
    /// <param name="step">The step.</param>
    /// <returns>The new length. It is the old one until the drag has gone half a step.</returns>
    public static float ChangeEdge(float edge, float distance, float step)
        => MathF.Abs(distance) < step * 0.5f ? edge : MathF.Max(MathF.Round((edge + distance) / step) * step, MathF.Min(edge, step));
}
