#nullable enable

using System;

namespace TombEditor.Rendering.Particles;

/// <summary>
/// The way of a particle after a number of ticks, without going through the ticks. A drag of n takes the 2^n-th part of the speed away in each tick, so the ways of the ticks are a geometric series.
/// </summary>
internal static class ParticleMotion
{
    /// <summary>The strongest drag is 1 and the weakest one this; 0 is none.</summary>
    public const int MaxDrag = 8;

    /// <summary>The number of ticks that a particle can live.</summary>
    public const int MaxTicks = 128;

    private static readonly float[] s_slowedDistances = SumSlowedDistances();

    /// <summary>Gets the way of a particle that starts with the speed 1.</summary>
    /// <param name="drag">The drag.</param>
    /// <param name="ticks">The number of ticks, less than <see cref="MaxTicks"/>.</param>
    public static float GetSlowedDistance(int drag, int ticks)
        => s_slowedDistances[(drag * MaxTicks) + ticks];

    /// <summary>Gets how far a particle is above the place where it started.</summary>
    /// <param name="speed">The speed upwards at the start.</param>
    /// <param name="lift">How much faster it gets with each tick.</param>
    /// <param name="maxSpeed">The highest speed, which counts only without a drag.</param>
    /// <param name="drag">The drag.</param>
    /// <param name="ticks">The number of ticks.</param>
    public static float GetRise(float speed, float lift, float maxSpeed, int drag, int ticks)
    {
        if (drag > 0)
        {
            // The speed goes towards the one at which the drag takes away as much as the lift adds.
            float kept = 1.0f - (1.0f / (1 << drag));
            float slowed = GetSlowedDistance(drag, ticks);
            return (speed * slowed) + (lift * kept / (1.0f - kept) * (ticks - slowed));
        }

        if (lift <= 0.0f || speed >= maxSpeed)
            return MathF.Min(speed, maxSpeed) * ticks;

        float faster = MathF.Min(ticks, MathF.Floor((maxSpeed - speed) / lift));
        return (speed * faster) + (lift * faster * (faster + 1.0f) / 2.0f) + (maxSpeed * (ticks - faster));
    }

    private static float[] SumSlowedDistances()
    {
        var distances = new float[(MaxDrag + 1) * MaxTicks];

        for (int drag = 0; drag <= MaxDrag; drag++)
        {
            float kept = drag == 0 ? 1.0f : 1.0f - (1.0f / (1 << drag));
            float speed = 1.0f;

            for (int ticks = 1; ticks < MaxTicks; ticks++)
            {
                speed *= kept;
                distances[(drag * MaxTicks) + ticks] = distances[(drag * MaxTicks) + ticks - 1] + speed;
            }
        }

        return distances;
    }
}
