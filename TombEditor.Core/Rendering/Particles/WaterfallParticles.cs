using System;
using System.Collections.Generic;
using System.Numerics;
using TombLib.LevelData;

namespace TombEditor.Rendering.Particles;

/// <summary>The drops of a waterfall emitter of Tomb Engine and the mist where they land. As the other effects, they are a function of the time alone.</summary>
internal static class WaterfallParticles
{
    /// <summary>The number of particles that the game has at most. There the oldest ones are missing beyond it, and here every waterfall gets thinner.</summary>
    public const int MaxParticles = 8192;

    // Each tick, a waterfall sends out a drop for every so many units of its width.
    private const float WidthOfDrop = 480.0f;

    private const int DropLife = 100;
    private const int MistLife = 8;
    private const float Gravity = 3.75f;

    // The game counts these turns in 4096ths.
    private const float TurnUnit = MathF.Tau / 4096.0f;

    /// <summary>Adds the drops and the mist that are there at a time.</summary>
    /// <param name="particles">The particles. Their places are measured from the middle of the row in which the drops start.</param>
    /// <param name="look">What the emitter shows.</param>
    /// <param name="depths">How far the drops fall in each part of the row, from one end to the other. The drops of a part with a negative depth start in a wall and are not there.</param>
    /// <param name="share">The part of the drops to add, up to 1, which keeps many waterfalls within <see cref="MaxParticles"/>.</param>
    /// <param name="tick">The time.</param>
    /// <param name="seed">What tells one emitter from another.</param>
    public static void AddTo(List<Particle> particles, in EmitterLook look, ReadOnlySpan<float> depths, float share, int tick, int seed)
    {
        if (look.Waterfall is not { } waterfall)
            return;

        int drops = GetDrops(waterfall.Width);
        int shown = (int)MathF.Ceiling(drops * share);
        float deepest = 0.0f;

        foreach (float depth in depths)
            deepest = MathF.Max(deepest, depth);

        int oldest = GetOldest(deepest);

        for (int age = oldest; age > 0; age--)
        {
            int birth = tick - age + 1;
            float scale = new ParticleRandom(~seed, birth).NextWhole(new(3.0f, 5.0f));

            for (int drop = 0; drop < shown; drop++)
            {
                var random = new ParticleRandom(seed, unchecked((birth * drops) + drop));
                float place = random.Next();
                float speed = random.Next(new(0.0f, 0.5f));
                float depth = depths[(int)(place * depths.Length)];

                if (depth < 0.0f)
                    continue;

                int fallTicks = GetFallTicks(speed, depth);
                Vector3 start = waterfall.Across * ((place - 0.5f) * waterfall.Width);

                if (age <= Math.Min(fallTicks, DropLife - 1))
                    particles.Add(CreateDrop(ref random, look, start, speed, scale, age));
                else if (age > fallTicks && age < fallTicks + MistLife && fallTicks < DropLife - 1 && random.Next() < 0.5f)
                    particles.Add(CreateMist(ref random, look, start, speed, fallTicks, age - fallTicks));
            }
        }
    }

    /// <summary>Gets about how many particles a waterfall has at a time.</summary>
    /// <param name="width">The width of the row in which the drops start.</param>
    /// <param name="deepest">How far the drops fall at most.</param>
    public static int GetCount(float width, float deepest)
        => GetDrops(width) * GetOldest(deepest);

    /// <summary>Gets the number of ticks after which a drop has fallen at least so far. No drop falls longer than it lives.</summary>
    /// <param name="speed">The speed down with which the drop starts.</param>
    /// <param name="depth">How far it falls.</param>
    public static int GetFallTicks(float speed, float depth)
    {
        if (depth <= 0.0f)
            return 0;

        float first = speed + (Gravity / 2.0f);
        return Math.Min((int)MathF.Ceiling((MathF.Sqrt((first * first) + (2.0f * Gravity * depth)) - first) / Gravity), DropLife);
    }

    // The drops of each tick.
    private static int GetDrops(float width)
        => (int)MathF.Ceiling(width / WidthOfDrop);

    // The age of the oldest particle, counted from the start of its drop.
    private static int GetOldest(float deepest)
        => GetFallTicks(0.0f, deepest) + MistLife;

    private static Particle CreateDrop(ref ParticleRandom random, in EmitterLook look, Vector3 start, float speed, float scale, int age)
    {
        // This number tells whether mist comes after the drop.
        random.Next();

        Vector3 color = Shade(look.Color / 4.0f, ref random);
        float size = GetDropSize(ref random, look, age) * scale;
        float angle = (random.Next() * MathF.Tau) + (random.NextWhole(ParticleRange.Around(18.0f)) * TurnUnit * age);

        return new Particle(GetDropPlace(look, start, speed, age), size, size, angle, color, age / (float)DropLife, false) { Picture = random.Next() < 1.0f / 2.2f ? 2 : 0 };
    }

    private static Particle CreateMist(ref ParticleRandom random, in EmitterLook look, Vector3 start, float speed, int fallTicks, int age)
    {
        const float Lift = 80.0f;
        const float Rise = 2.0f;
        const float Scale = 3.0f;

        // The mist takes the color and the size of its drop and adds to both.
        Vector3 dropColor = Shade(look.Color / 4.0f, ref random);
        float fullSize = (62.0f / 16.0f * GetDropSize(ref random, look, fallTicks)) + (random.Next() < 0.5f ? 8.0f : 0.0f);
        Vector3 color = Shade(dropColor + new Vector3(40.0f / 255.0f), ref random);

        float share = age / (float)MistLife;
        float size = fullSize * (0.25f + (0.75f * share)) * Scale;
        Vector3 place = GetDropPlace(look, start, speed, fallTicks) + new Vector3(0.0f, Lift + random.Next(new(0.0f, 16.0f)) + (Rise * age), 0.0f);
        float angle = (random.Next() * MathF.Tau) + (random.NextWhole(ParticleRange.Around(16.0f)) * TurnUnit * age);

        return new Particle(place, size, size, angle, color * (1.0f - share), share, false) { Picture = random.Next() < 0.5f ? 2 : 1 };
    }

    private static Vector3 GetDropPlace(in EmitterLook look, Vector3 start, float speed, int age)
        => start + (look.Waterfall!.Value.Velocity * age) - (Vector3.UnitY * age * (speed + (Gravity * (age + 1) / 2.0f)));

    private static float GetDropSize(ref ParticleRandom random, in EmitterLook look, int age)
    {
        (ParticleRange start, ParticleRange end) = look.Waterfall!.Value.HasLargeDrops ? (new(24.5f, 43.5f), new(98.0f, 174.0f)) : (new ParticleRange(20.0f, 25.5f), new ParticleRange(40.0f, 51.0f));
        float first = random.Next(start);
        return first + ((random.Next(end) - first) * age / DropLife);
    }

    // Makes a color a little brighter or darker.
    private static Vector3 Shade(Vector3 color, ref ParticleRandom random)
        => Vector3.Clamp(color + new Vector3(random.NextWhole(ParticleRange.Around(8.0f)) / 255.0f), Vector3.Zero, Vector3.One);
}
