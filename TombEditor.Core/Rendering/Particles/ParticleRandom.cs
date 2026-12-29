#nullable enable

namespace TombEditor.Rendering.Particles;

/// <summary>The random numbers of one particle, which are the same each time that it is asked for.</summary>
internal struct ParticleRandom
{
    private uint _state;

    /// <summary>Makes the numbers of a particle.</summary>
    /// <param name="seed">What tells one emitter from another.</param>
    /// <param name="index">What tells one particle of the emitter from another.</param>
    public ParticleRandom(int seed, int index)
        => _state = unchecked(((uint)seed * 0x9E3779B9u) ^ ((uint)index * 0x85EBCA6Bu));

    /// <summary>Gets the next number between 0 and 1, without 1.</summary>
    public float Next()
    {
        unchecked
        {
            _state += 0x9E3779B9u;
            uint mixed = _state;
            mixed = (mixed ^ (mixed >> 16)) * 0x21F0AAADu;
            mixed = (mixed ^ (mixed >> 15)) * 0x735A2D97u;
            mixed ^= mixed >> 15;
            return (mixed >> 8) * (1.0f / (1 << 24));
        }
    }

    /// <summary>Gets a number of a range.</summary>
    public float Next(ParticleRange range)
        => range.Least + ((range.Most - range.Least) * Next());

    /// <summary>Gets a whole number of a range, both ends included.</summary>
    public int NextWhole(ParticleRange range)
        => (int)(range.Least + ((range.Most - range.Least + 1.0f) * Next()));
}
