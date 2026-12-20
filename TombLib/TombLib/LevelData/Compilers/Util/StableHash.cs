#nullable enable

using System.Numerics;

namespace TombLib.LevelData.Compilers.Util;

/// <summary>
/// Hash codes that are the same in every process. <see cref="System.HashCode"/> and string hash codes are seeded per
/// process, so a compiler that depends on them can give a different result on each run.
/// </summary>
internal static class StableHash
{
    private const int Seed = unchecked((int)2166136261);
    private const int Prime = 16777619;

    /// <summary>The hash to start a combination with.</summary>
    public static int Start => Seed;

    /// <summary>Mixes <paramref name="value"/> into <paramref name="hash"/> (FNV-1a over 32-bit words).</summary>
    public static int Add(int hash, int value)
        => unchecked((hash ^ value) * Prime);

    /// <summary>
    /// Mixes <paramref name="value"/> into <paramref name="hash"/>. Zero and negative zero give the same hash, as they
    /// compare equal.
    /// </summary>
    public static int Add(int hash, float value)
        => Add(hash, value.GetHashCode());

    /// <summary>Mixes the three components of <paramref name="value"/> into <paramref name="hash"/>.</summary>
    public static int Add(int hash, Vector3 value)
        => Add(Add(Add(hash, value.X), value.Y), value.Z);
}
