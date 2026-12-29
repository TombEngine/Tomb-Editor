#nullable enable

using System;
using System.Numerics;

namespace TombEditor.Rendering.Particles;

/// <summary>Everything that a particle starts with, which settles where it is at each moment of its life. The times are in ticks of the game, and the speeds in units per tick.</summary>
internal struct ParticleLife
{
    /// <summary>The number of ticks after which the particle is gone.</summary>
    public int Length;

    /// <summary>The number of ticks in which the color goes from the first to the second.</summary>
    public int ColorTicks;

    /// <summary>The number of ticks at the end in which the color gets black.</summary>
    public int FadeTicks;

    public Vector3 StartColor;
    public Vector3 EndColor;
    public Vector3 Position;
    public Vector3 Velocity;

    /// <summary>What slows down the particle to the sides (<see cref="ParticleMotion"/>).</summary>
    public int SideDrag;

    /// <summary>What slows down the particle on its way up.</summary>
    public int RiseDrag;

    /// <summary>How much faster the particle rises with each tick.</summary>
    public float Lift;

    /// <summary>The highest speed upwards. It is not known to a particle with a drag on its way up.</summary>
    public float MaxRise;

    public float StartSize;
    public float EndSize;

    /// <summary>How much higher the particle is than wide.</summary>
    public float Stretch;

    public float Angle;
    public float Turn;

    /// <summary>Whether the particle has the sprites of a plain fire (<see cref="Particle.IsOfFire"/>).</summary>
    public bool IsOfFire;

    /// <summary>Shows the particle at an age.</summary>
    /// <param name="age">The number of ticks since the particle started, less than <see cref="Length"/>.</param>
    public readonly Particle At(int age)
    {
        float share = age / (float)Length;
        float side = ParticleMotion.GetSlowedDistance(SideDrag, age);
        var way = new Vector3(Velocity.X * side, ParticleMotion.GetRise(Velocity.Y, Lift, MaxRise, RiseDrag, age), Velocity.Z * side);
        float size = StartSize + ((EndSize - StartSize) * share);

        return new Particle(Position + way, size, size * Stretch, Angle + (Turn * age), GetColor(age), share, IsOfFire);
    }

    private readonly Vector3 GetColor(int age)
    {
        if (age < ColorTicks)
            return Vector3.Lerp(StartColor, EndColor, age / (float)ColorTicks);

        int left = Length - age;
        return left < FadeTicks ? EndColor * (left / (float)FadeTicks) : EndColor;
    }
}
