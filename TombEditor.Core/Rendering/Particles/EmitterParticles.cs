using System;
using System.Collections.Generic;
using System.Numerics;
using TombLib.LevelData;
using TombLib.LevelData.Engines;

namespace TombEditor.Rendering.Particles;

/// <summary>
/// The particles of the emitters. They are a function of the time alone, so nothing has to be kept from one picture to the next, and a picture of a time is always the same.
/// </summary>
/// <remarks>The numbers follow what the games do, with some simplifications: a jet keeps the length of its bursts, and speeds are not rounded to whole units.</remarks>
internal static class EmitterParticles
{
    // The number of ticks of the games in a second.
    private const int TicksPerSecond = 30;

    /// <summary>A tick at which every effect has all of its particles.</summary>
    public const int TypicalTick = 240;

    // The fires of the later games are copies of one cluster, so all of them look alike at a time.
    private const int SharedSeed = 0;

    // The size of the small fire that a jet leaves behind in its pauses.
    private const float PilotSize = 0.25f;

    /// <summary>Gets the tick of a time.</summary>
    /// <param name="time">The time.</param>
    public static int GetTick(TimeSpan time)
        => (int)(time.Ticks * TicksPerSecond / TimeSpan.TicksPerSecond);

    /// <summary>Gets the time at which a tick starts.</summary>
    /// <param name="tick">The tick.</param>
    public static TimeSpan GetStart(int tick)
        => new(((tick * TimeSpan.TicksPerSecond) + TicksPerSecond - 1) / TicksPerSecond);

    /// <summary>Adds the particles of an emitter.</summary>
    /// <param name="particles">The particles. Their places are measured from the emitter with its offset (<see cref="EmitterLook.Offset"/>).</param>
    /// <param name="style">The family of the game.</param>
    /// <param name="look">What the emitter shows. An effect without particles adds none, and so does a waterfall, which has to know the floor (<see cref="WaterfallParticles"/>).</param>
    /// <param name="tick">The time, or <see langword="null"/> for a typical moment.</param>
    /// <param name="seed">What tells one emitter from another.</param>
    public static void AddTo(List<Particle> particles, EmitterStyle style, in EmitterLook look, int? tick, int seed)
    {
        int time = tick ?? TypicalTick;

        switch (look.Effect)
        {
            case EmitterEffect.Fire:
                AddFire(particles, style, time, seed, look.Size, 1.0f);
                break;

            case EmitterEffect.TorchFire:
                AddAll(particles, FireRecipes.TorchOfTr3, time, seed, look.Size, 1.0f);
                break;

            case EmitterEffect.MovingFire:
                AddAll(particles, style == EmitterStyle.TombEngine ? FireRecipes.MovingOfTombEngine : FireRecipes.MovingOfTr4, time, seed, look.Size, 1.0f);
                break;

            case EmitterEffect.FlameGrid:
                FlameGrid.AddTo(particles, FireRecipes.GetGridJet(style), time, seed);
                break;

            case EmitterEffect.FlameJet when look.Jet is { } jet:
                time = tick ?? new JetRhythm(jet, seed).TypicalTick;
                JetParticles.AddFlame(particles, jet, time, seed);

                if (JetParticles.GetPilotLight(jet, time, seed) is > 0.0f and var light)
                    AddFire(particles, style, time, seed, PilotSize, light);

                break;

            case EmitterEffect.SideFlame when look.Jet is { } jet:
                JetParticles.AddSideFlame(particles, jet, tick ?? new JetRhythm(jet, seed).TypicalTick, seed);
                break;

            case EmitterEffect.WhiteSmoke or EmitterEffect.BlackSmoke or EmitterEffect.Steam:
                AddSmoke(particles, style, look, tick, seed);
                break;

            case EmitterEffect.Fireflies or EmitterEffect.DarkFlies:
                FireflyParticles.AddTo(particles, look, time, seed);
                break;
        }
    }

    private static void AddFire(List<Particle> particles, EmitterStyle style, int tick, int seed, float size, float brightness)
    {
        (ParticleRecipe[] recipes, int cluster) = style switch
        {
            EmitterStyle.Tr3 => (FireRecipes.OfTr3, seed),
            EmitterStyle.TombEngine => (FireRecipes.OfTombEngine, SharedSeed),
            _ => (FireRecipes.OfTr4, SharedSeed)
        };

        AddAll(particles, recipes, tick, cluster, size, brightness);
    }

    private static void AddAll(List<Particle> particles, ParticleRecipe[] recipes, int tick, int seed, float size, float brightness)
    {
        // Each kind of particle has random numbers of its own.
        for (int kind = 0; kind < recipes.Length; kind++)
            recipes[kind].AddTo(particles, tick, unchecked((seed * 31) + kind), size, brightness);
    }

    private static void AddSmoke(List<Particle> particles, EmitterStyle style, in EmitterLook look, int? tick, int seed)
    {
        if (look.Jet is { } jet)
            AddSmokeJet(particles, style, look.Effect, jet, tick ?? new JetRhythm(jet, seed).TypicalTick, seed);
        else if (look.Drift != Vector3.Zero)
            AddDriftingSmoke(particles, look, tick ?? TypicalTick, seed);
        else
            SmokeRecipes.Get(style, look.Effect).AddTo(particles, tick ?? TypicalTick, seed);
    }

    private static void AddDriftingSmoke(List<Particle> particles, in EmitterLook look, int tick, int seed)
    {
        ParticleRecipe recipe = SmokeRecipes.GetDrifting(look.Effect);

        for (int birth = tick - (int)recipe.Life.Most + 2; birth <= tick; birth++)
        {
            if (!recipe.IsBornIn(birth))
                continue;

            var random = new ParticleRandom(seed, birth);
            ParticleLife life = recipe.Create(ref random);
            int age = tick - birth + 1;

            if (age >= life.Length)
                continue;

            life.Velocity += look.Drift;
            particles.Add(life.At(age));
        }
    }

    private static void AddSmokeJet(List<Particle> particles, EmitterStyle style, EmitterEffect effect, in EmitterJet jet, int tick, int seed)
    {
        if (jet.IsSteady && style == EmitterStyle.Tr5)
        {
            JetParticles.AddStrongSteam(particles, jet.Direction, tick, seed);
            return;
        }

        if (!jet.IsSteady)
            JetParticles.AddPauseSmoke(particles, SmokeRecipes.Get(style, effect), jet, tick, seed);

        (float start, float end) = (style, effect) switch
        {
            (EmitterStyle.TombEngine, EmitterEffect.BlackSmoke) => (0.4f, 0.4f),
            (EmitterStyle.TombEngine, EmitterEffect.WhiteSmoke) => (0.4f, 0.25f),
            (EmitterStyle.TombEngine, _) => (0.33f, 1.0f),
            _ => (0.38f, 0.19f)
        };

        JetParticles.AddSmoke(particles, SmokeRecipes.GetOfJet(style), jet, tick, seed, start, end);
    }
}
