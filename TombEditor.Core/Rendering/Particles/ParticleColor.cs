#nullable enable

using System.Numerics;

namespace TombEditor.Rendering.Particles;

/// <summary>The colors between which a particle gets one at random. The parts go up to 255.</summary>
/// <param name="Red">The red parts.</param>
/// <param name="Green">The green parts.</param>
/// <param name="Blue">The blue parts.</param>
internal readonly record struct ParticleColor(ParticleRange Red, ParticleRange Green, ParticleRange Blue)
{
    /// <summary>Gets one gray.</summary>
    /// <param name="brightness">The brightness, up to 255.</param>
    public static ParticleColor Gray(float brightness)
        => new(brightness, brightness, brightness);

    /// <summary>Picks a color, where 1 is the brightest.</summary>
    /// <param name="random">The random numbers of the particle.</param>
    public Vector3 Pick(ref ParticleRandom random)
        => new Vector3(random.Next(Red), random.Next(Green), random.Next(Blue)) / 255.0f;
}
