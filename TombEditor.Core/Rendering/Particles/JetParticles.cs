using System;
using System.Collections.Generic;
using System.Numerics;
using TombLib.LevelData;

namespace TombEditor.Rendering.Particles;

/// <summary>The particles of the jets, which get faster and larger with the force of the jet.</summary>
internal static class JetParticles
{
    // The most ticks that a particle of each jet lives.
    private const int LongestFlame = 40;
    private const int LongestSideFlame = 36;
    private const int LongestSmoke = 24;

    private const float FullFlame = 256.0f;
    private const float FullSmoke = 128.0f;

    /// <summary>Adds the jet of fire of Tomb Raider IV, V and Tomb Engine.</summary>
    /// <param name="particles">The particles.</param>
    /// <param name="jet">The jet.</param>
    /// <param name="tick">The time.</param>
    /// <param name="seed">What tells one emitter from another.</param>
    public static void AddFlame(List<Particle> particles, in EmitterJet jet, int tick, int seed)
    {
        var rhythm = new JetRhythm(jet, seed);

        for (int birth = tick - LongestFlame; birth <= tick; birth++)
        {
            float force = GetFlameForce(rhythm, birth);

            if (force <= 0.0f)
                continue;

            var random = new ParticleRandom(seed, birth);
            Add(particles, CreateFlame(jet.Direction, force, ref random), tick - birth + 1);
        }
    }

    /// <summary>Tells how bright the small fire is that burns at the emitter in the pauses of its jet.</summary>
    /// <param name="jet">The jet.</param>
    /// <param name="tick">The time.</param>
    /// <param name="seed">What tells one emitter from another.</param>
    /// <returns>The brightness from 0 to 1.</returns>
    public static float GetPilotLight(in EmitterJet jet, int tick, int seed)
    {
        float share = Math.Min(new JetRhythm(jet, seed).Blows(tick, out int since) ? 32 - Math.Min(since, 32) : since, 32) / 32.0f;
        return jet.IsSteady ? 0.0f : share;
    }

    /// <summary>Adds the side flame of Tomb Raider III.</summary>
    /// <param name="particles">The particles.</param>
    /// <param name="jet">The jet.</param>
    /// <param name="tick">The time.</param>
    /// <param name="seed">What tells one emitter from another.</param>
    public static void AddSideFlame(List<Particle> particles, in EmitterJet jet, int tick, int seed)
    {
        var rhythm = new JetRhythm(jet, seed);

        for (int birth = tick - LongestSideFlame; birth <= tick; birth++)
        {
            // It sends out a particle in every other tick.
            if ((birth & 1) == 0)
                continue;

            var random = new ParticleRandom(seed, birth);
            bool blows = rhythm.Blows(birth, out int since);
            float speed = blows ? 16.0f * Math.Min(Math.Min(since, 9), (jet.LongestBurst - since) + 1) + random.Next(new(0.0f, 32.0f)) : random.Next(new(0.0f, 2.0f));

            if (!blows && random.Next() < 0.125f)
                speed += 8.0f;

            Add(particles, CreateSideFlame(jet.Direction, speed, blows, ref random), tick - birth + 1);
        }
    }

    /// <summary>Adds a jet of smoke or steam.</summary>
    /// <param name="particles">The particles.</param>
    /// <param name="recipe">The rising smoke from which the jet has the lift.</param>
    /// <param name="jet">The jet.</param>
    /// <param name="tick">The time.</param>
    /// <param name="seed">What tells one emitter from another.</param>
    /// <param name="ticks">The number of ticks that a particle lives.</param>
    /// <param name="startColor">The gray of the smoke at the start.</param>
    /// <param name="endColor">The gray of the smoke at the end.</param>
    public static void AddSmoke(List<Particle> particles, ParticleRecipe recipe, in EmitterJet jet, int tick, int seed, ParticleRange ticks, float startColor, float endColor)
    {
        var rhythm = new JetRhythm(jet, seed);

        for (int birth = tick - LongestSmoke; birth <= tick; birth++)
        {
            bool blows = rhythm.Blows(birth, out int since);
            float force = blows ? Math.Min(since + 1.0f, 16.0f) * 8.0f : FullSmoke - ((since + 1.0f) * 8.0f);

            if (force <= 0.0f)
                continue;

            var random = new ParticleRandom(seed, birth);

            if (force >= FullSmoke)
                force = random.Next(new(FullSmoke / 2.0f, FullSmoke));

            float size = random.Next(new(512.0f, 636.0f));

            Add(particles, new ParticleLife
            {
                Length = random.NextWhole(ticks),
                ColorTicks = random.NextWhole(new(6.0f, 9.0f)),
                FadeTicks = 6,
                StartColor = new Vector3(startColor),
                EndColor = new Vector3(endColor),
                Position = PickAround(32.0f, ref random),
                Velocity = (jet.Direction * force) + new Vector3(0.0f, random.Next(recipe.Rise), 0.0f),
                SideDrag = 4,
                Lift = random.Next(recipe.Lift),
                MaxRise = random.Next(recipe.MaxRise),
                StartSize = size / 2.0f,
                EndSize = size,
                Stretch = 1.0f,
                Angle = random.Next() * MathF.Tau,
                Turn = random.Next(ParticleRange.Around(0.02f))
            }, tick - birth + 1);
        }
    }

    /// <summary>Adds the usual smoke that rises in the pauses of a jet.</summary>
    /// <param name="particles">The particles.</param>
    /// <param name="recipe">The smoke.</param>
    /// <param name="jet">The jet.</param>
    /// <param name="tick">The time.</param>
    /// <param name="seed">What tells one emitter from another.</param>
    public static void AddPauseSmoke(List<Particle> particles, ParticleRecipe recipe, in EmitterJet jet, int tick, int seed)
    {
        var rhythm = new JetRhythm(jet, seed);

        for (int birth = tick - (int)recipe.Life.Most + 2; birth <= tick; birth++)
        {
            if (!recipe.IsBornIn(birth) || rhythm.Blows(birth, out _))
                continue;

            // The jet has particles that start in the same ticks.
            var random = new ParticleRandom(~seed, birth);
            Add(particles, recipe.Create(ref random), tick - birth + 1);
        }
    }

    /// <summary>Adds the steam of Tomb Raider V that never stops. It is stronger than one with pauses, and each particle has a force of its own.</summary>
    /// <param name="particles">The particles.</param>
    /// <param name="direction">The direction, one unit long.</param>
    /// <param name="tick">The time.</param>
    /// <param name="seed">What tells one emitter from another.</param>
    public static void AddStrongSteam(List<Particle> particles, Vector3 direction, int tick, int seed)
    {
        for (int birth = tick - LongestSmoke; birth <= tick; birth++)
        {
            // It sends out a particle in every other tick.
            if ((birth & 1) != 0)
                continue;

            var random = new ParticleRandom(seed, birth);
            float force = random.Next(new(32.0f, 544.0f));
            float size = MathF.Min(force * random.Next(new(8.0f, 10.0f)), 2040.0f);

            Add(particles, new ParticleLife
            {
                Length = random.NextWhole(new(16.0f, 19.0f)),
                ColorTicks = 2,
                FadeTicks = 2,
                EndColor = new Vector3(0.19f),
                Position = PickAround(32.0f, ref random),
                Velocity = (direction * force) + new Vector3(0.0f, random.Next(new(0.5f, 1.0f)), 0.0f),
                SideDrag = 4,
                Lift = random.Next(new(0.25f, 0.75f)),
                MaxRise = random.Next(new(8.0f, 15.0f)),
                StartSize = size / 4.0f,
                EndSize = size,
                Stretch = 1.0f,
                Angle = random.Next() * MathF.Tau,
                Turn = random.Next(ParticleRange.Around(0.02f))
            }, tick - birth + 1);
        }
    }

    // The jet grows for half a second, flickers while it blows, and dies down fast.
    private static float GetFlameForce(in JetRhythm rhythm, int tick)
    {
        if (!rhythm.Blows(tick, out int since))
            return FullFlame * MathF.Pow(0.75f, since + 1) is var left && left >= 0.03f ? left : 0.0f;

        float grown = (since + 1.0f) * 16.0f;
        return grown < FullFlame ? grown : 8.0f + ((tick * 96) & 224);
    }

    private static ParticleLife CreateFlame(Vector3 direction, float force, ref ParticleRandom random)
    {
        float speed = MathF.Max(force + (random.Next() * 16.0f), 16.0f);
        float size = 4.0f * (random.Next(new(16.0f, 31.0f)) + (speed / 2.0f));
        bool isUpright = direction.Y > 0.999f;

        // A jet to the side starts a little higher and is slower, and its fire rises at the end.
        Vector3 velocity = PickAround(4.0f, ref random);
        velocity = isUpright ? velocity with { Y = speed } : velocity + (direction * speed * 0.75f);

        return new ParticleLife
        {
            Length = (int)(speed / 16.0f) + random.NextWhole(new(16.0f, 23.0f)),
            ColorTicks = 8,
            FadeTicks = 8,
            StartColor = FireRecipes.Blue.Pick(ref random),
            EndColor = FireRecipes.Yellow.Pick(ref random),
            Position = PickAround(16.0f, ref random) + (isUpright ? Vector3.Zero : new Vector3(0.0f, 64.0f, 0.0f)),
            Velocity = velocity,
            SideDrag = 3,
            RiseDrag = 3,
            Lift = isUpright ? random.Next(new(0.5f, 1.5f)) : ((speed / 16.0f) + (random.Next() * speed / 8.0f)) / 32.0f,
            StartSize = size / 2.0f,
            EndSize = isUpright ? size * 1.25f : size,
            Stretch = 1.0f,
            Angle = random.Next() * MathF.Tau,
            Turn = random.Next(ParticleRange.Around(0.04f))
        };
    }

    private static ParticleLife CreateSideFlame(Vector3 direction, float speed, bool blows, ref ParticleRandom random)
    {
        float size = random.Next(new(1024.0f, 1272.0f)) * (blows ? 1.0f : 0.25f);
        Vector3 drift = PickAround(2.0f, ref random);

        return new ParticleLife
        {
            Length = random.NextWhole(new(28.0f, 35.0f)),
            ColorTicks = random.NextWhole(new(12.0f, 15.0f)),
            FadeTicks = 8,
            StartColor = FireRecipes.Blue.Pick(ref random),
            EndColor = FireRecipes.Yellow.Pick(ref random),
            Position = PickAround(16.0f, ref random) + (direction * random.Next(ParticleRange.Around(128.0f))),
            Velocity = (direction * speed) + (drift with { Y = random.Next(new(0.2f, 0.4f)) }),
            SideDrag = 4,
            Lift = random.Next(new(0.25f, 0.75f)),
            MaxRise = random.Next(new(8.0f, 15.0f)),
            StartSize = size / 2.0f,
            EndSize = size,
            Stretch = 1.0f
        };
    }

    private static Vector3 PickAround(float reach, ref ParticleRandom random)
        => new(random.Next(ParticleRange.Around(reach)), random.Next(ParticleRange.Around(reach)), random.Next(ParticleRange.Around(reach)));

    private static void Add(List<Particle> particles, in ParticleLife life, int age)
    {
        if (age < life.Length)
            particles.Add(life.At(age));
    }
}
