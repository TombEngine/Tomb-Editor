#nullable enable

using System;
using System.Collections.Generic;
using System.Numerics;

namespace TombEditor.Rendering.Particles;

/// <summary>How one kind of particle of an effect comes about. The times are in ticks of the game, 30 in a second, and the speeds in units per tick.</summary>
internal sealed record ParticleRecipe
{
    /// <summary>Gets the number of ticks after which the emitter starts over.</summary>
    public int Interval { get; init; } = 1;

    /// <summary>Gets the number of ticks at the start of each interval that send out a particle.</summary>
    public int Births { get; init; } = 1;

    /// <summary>Gets how often the game draws the same particle, which makes it brighter.</summary>
    public int Copies { get; init; } = 1;

    public required ParticleRange Life { get; init; }

    public ParticleRange ColorTicks { get; init; } = 1.0f;

    public int FadeTicks { get; init; }

    public required ParticleColor StartColor { get; init; }

    public required ParticleColor EndColor { get; init; }

    /// <summary>Gets how far the particle starts from the emitter to the sides.</summary>
    public ParticleRange Spread { get; init; }

    /// <summary>Gets how far the particle starts above the emitter.</summary>
    public ParticleRange Height { get; init; }

    /// <summary>Gets the speed to the sides.</summary>
    public ParticleRange Drift { get; init; }

    public int SideDrag { get; init; }

    /// <summary>Gets the speed upwards.</summary>
    public ParticleRange Rise { get; init; }

    public int RiseDrag { get; init; }

    /// <summary>Gets how much faster the particle rises with each tick.</summary>
    public ParticleRange Lift { get; init; }

    public ParticleRange MaxRise { get; init; } = float.MaxValue;

    /// <summary>Gets the size of the particle, of which it has only a part at the start or at the end.</summary>
    public required ParticleRange Size { get; init; }

    public float StartShare { get; init; } = 1.0f;

    public float EndShare { get; init; } = 1.0f;

    /// <summary>Gets how much higher the particle is than wide.</summary>
    public ParticleRange Stretch { get; init; } = 1.0f;

    /// <summary>Gets the part of the particles that turn.</summary>
    public float SpinChance { get; init; }

    /// <summary>Gets the turn with each tick in radians, to either side.</summary>
    public ParticleRange Spin { get; init; }

    /// <summary>Gets a value indicating whether the particles have the sprites of a plain fire.</summary>
    public bool IsOfFire { get; init; }

    /// <summary>Tells whether the emitter sends out a particle in a tick.</summary>
    /// <param name="tick">The tick.</param>
    public bool IsBornIn(int tick)
        => (((tick % Interval) + Interval) % Interval) < Births;

    /// <summary>Settles everything about one particle.</summary>
    /// <param name="random">The random numbers of the particle.</param>
    public ParticleLife Create(ref ParticleRandom random)
    {
        float size = random.Next(Size);

        var life = new ParticleLife
        {
            Length = random.NextWhole(Life),
            ColorTicks = random.NextWhole(ColorTicks),
            FadeTicks = FadeTicks,
            StartColor = StartColor.Pick(ref random),
            EndColor = EndColor.Pick(ref random),
            Position = new Vector3(random.Next(Spread), random.Next(Height), random.Next(Spread)),
            Velocity = new Vector3(random.Next(Drift), random.Next(Rise), random.Next(Drift)),
            SideDrag = SideDrag,
            RiseDrag = RiseDrag,
            Lift = random.Next(Lift),
            MaxRise = random.Next(MaxRise),
            StartSize = size * StartShare,
            EndSize = size * EndShare,
            Stretch = random.Next(Stretch),
            IsOfFire = IsOfFire
        };

        if (random.Next() < SpinChance)
        {
            life.Angle = random.Next() * MathF.Tau;
            life.Turn = random.Next() < 0.5f ? -random.Next(Spin) : random.Next(Spin);
        }

        return life;
    }

    /// <summary>Adds the particles that are there at a time.</summary>
    /// <param name="particles">The particles.</param>
    /// <param name="tick">The time.</param>
    /// <param name="seed">What tells one emitter from another.</param>
    /// <param name="size">The size of the effect, where 1 leaves it as it is.</param>
    /// <param name="brightness">The brightness of the effect, where 1 leaves it as it is.</param>
    public void AddTo(List<Particle> particles, int tick, int seed, float size = 1.0f, float brightness = 1.0f)
    {
        for (int birth = tick - (int)Life.Most + 2; birth <= tick; birth++)
        {
            if (!IsBornIn(birth))
                continue;

            var random = new ParticleRandom(seed, birth);
            ParticleLife life = Create(ref random);
            int age = tick - birth + 1;

            if (age >= life.Length)
                continue;

            Particle particle = life.At(age);
            particle = particle with { Position = particle.Position * size, Width = particle.Width * size, Height = particle.Height * size, Color = particle.Color * brightness };

            for (int copy = 0; copy < Copies; copy++)
                particles.Add(particle);
        }
    }
}
