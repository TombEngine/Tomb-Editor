using System;
using System.Collections.Generic;
using System.Numerics;
using TombLib.LevelData;

namespace TombEditor.Rendering.Particles;

/// <summary>
/// The flies of a firefly emitter of Tomb Engine. In the game each one turns towards another random place in every tick, so its way cannot be known without going through it. Here a fly goes along two circles at
/// once and up and down, with the speed of the game and as far from the middle as the flies of the game are on average.
/// </summary>
internal static class FireflyParticles
{
    private const int Count = 20;
    private const float Speed = 26.0f;
    private const float Size = 9.0f;

    // The parts of the way that the two circles have. The sum of their squares is 2, which keeps the average distance.
    private const float LargeCircle = 1.2f;
    private const float SmallCircle = 0.75f;

    // A fly shines, gets dark, stays dark and gets bright again. The times are in ticks.
    private const int ShineTicks = 100;
    private const int ChangeTicks = 120;

    /// <summary>Adds the flies as they are at a time.</summary>
    /// <param name="particles">The particles. Their places are measured from the middle of the swarm.</param>
    /// <param name="look">What the emitter shows.</param>
    /// <param name="tick">The time.</param>
    /// <param name="seed">What tells one emitter from another.</param>
    public static void AddTo(List<Particle> particles, in EmitterLook look, int tick, int seed)
    {
        bool isDark = look.Effect == EmitterEffect.DarkFlies;

        // Measured over a long time with the rules of the game: the usual distance along each axis.
        float side = look.Spread == 0 ? 112.0f : 212.0f * MathF.Sqrt(look.Spread);
        float height = look.Spread == 0 ? 17.0f : 78.0f * MathF.Sqrt(look.Spread);

        for (int fly = 0; fly < Count; fly++)
        {
            var random = new ParticleRandom(seed, fly);

            float size = random.Next(new(0.7f, 1.3f));
            Vector2 place = Circle(ref random, side * size * LargeCircle, tick) + Circle(ref random, side * size * SmallCircle, tick);
            float up = Circle(ref random, height * MathF.Sqrt(2.0f), tick, Speed / 4.0f).X;

            float light = GetLight(tick + random.NextWhole(new(1.0f, 400.0f)));
            Vector3 color = isDark ? Vector3.One : Vector3.Clamp(look.Color + new Vector3(random.Next(ParticleRange.Around(0.1f))), Vector3.Zero, Vector3.One);

            particles.Add(new Particle(new Vector3(place.X, up, place.Y), Size, Size, 0.0f, color * light, 0.5f, false) { Picture = isDark ? 1 : 0 });
        }
    }

    // The place on a circle that a fly goes round in one of both directions. Both circles together give the fly its speed.
    private static Vector2 Circle(ref ParticleRandom random, float radius, int tick, float speed = Speed * 0.7f)
    {
        double turn = (random.Next() < 0.5f ? -speed : speed) / radius;
        (float sin, float cos) = MathF.SinCos((float)(((tick * turn) + (random.Next() * Math.Tau)) % Math.Tau));
        return new Vector2(cos, sin) * radius;
    }

    private static float GetLight(int tick)
    {
        const int Length = 2 * (ShineTicks + ChangeTicks);
        int time = ((tick % Length) + Length) % Length;

        // The second half is the first one the other way round.
        bool isGettingBright = time >= Length / 2;
        float change = Math.Max(time % (Length / 2) - ShineTicks, 0) / (float)ChangeTicks;
        return isGettingBright ? change : 1.0f - change;
    }
}
