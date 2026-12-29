#nullable enable

namespace TombEditor.Rendering.Particles;

/// <summary>The numbers between which a particle gets one at random.</summary>
/// <param name="Least">The least number.</param>
/// <param name="Most">The largest number.</param>
internal readonly record struct ParticleRange(float Least, float Most)
{
    /// <summary>Gets the range of one number and its opposite.</summary>
    /// <param name="reach">The number.</param>
    public static ParticleRange Around(float reach)
        => new(-reach, reach);

    public static implicit operator ParticleRange(float value)
        => new(value, value);

    public static ParticleRange operator *(ParticleRange range, float factor)
        => new(range.Least * factor, range.Most * factor);
}
