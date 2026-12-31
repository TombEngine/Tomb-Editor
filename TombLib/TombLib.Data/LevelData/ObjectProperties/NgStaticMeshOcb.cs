#nullable enable

namespace TombLib.LevelData.ObjectProperties;

/// <summary>
/// The bit layout of the OCB of a static mesh in TRNG, where it holds the flags of the static mesh, as the static mesh window reads and writes it. Bits 2 to 11 are either the ten
/// collision and transparency flags or, when <see cref="StaticMeshFlags.Scalable"/> is set, the scale of the mesh; <see cref="StaticMeshFlags.SpecificShatter"/> counts in both modes. The
/// two lowest bits and the two highest are not flags, and an encode keeps them as they were.
/// </summary>
public static class NgStaticMeshOcb
{
    /// <summary>The largest scale that the OCB holds, in hundredths of the size of the model (100 is the size of the model).</summary>
    public const int MaxScale = 1023;

    /// <summary>The flags that share their bits with the scale: they count only while the static mesh is not scalable.</summary>
    public const StaticMeshFlags StandardFlags =
        StaticMeshFlags.DisableCollision |
        StaticMeshFlags.GlassTrasparency |
        StaticMeshFlags.IceTrasparency |
        StaticMeshFlags.DamageLaraOnCollision |
        StaticMeshFlags.BurnLaraOnCollision |
        StaticMeshFlags.ExplodeKillingOnCollision |
        StaticMeshFlags.PoisonLaraOnCollision |
        StaticMeshFlags.HugeCollision |
        StaticMeshFlags.HardShatter |
        StaticMeshFlags.EnableHeavyTriggerOnCollision;

    // The bits that hold the scale, four steps per hundredth.
    private const int ScaleBits = 4095;
    private const int ScaleStep = 4;

    /// <summary>Tells whether the bit of a flag is set in an OCB. A standard flag reads the raw bit, which holds part of the scale while the mesh is scalable.</summary>
    /// <param name="ocb">The OCB.</param>
    /// <param name="flag">The flag.</param>
    /// <returns><see langword="true"/> when the bit is set.</returns>
    public static bool Has(short ocb, StaticMeshFlags flag)
        => (ocb & (ushort)flag) != 0;

    /// <summary>Reads the scale of a scalable static mesh.</summary>
    /// <param name="ocb">The OCB.</param>
    /// <returns>The scale in hundredths of the size of the model, from 0 to <see cref="MaxScale"/>.</returns>
    public static int ScaleOf(short ocb)
        => (int)MathC.Clamp((ocb & ScaleBits) / (float)ScaleStep, 0.0f, MaxScale);

    /// <summary>Writes flags into an OCB, as the static mesh window does when a check box changes.</summary>
    /// <param name="previous">The OCB before, whose bits that are not flags are kept.</param>
    /// <param name="flags">
    /// The flags. With <see cref="StaticMeshFlags.Scalable"/> the standard flags are left out and <paramref name="scale"/> takes their bits; <see cref="StaticMeshFlags.SpecificShatter"/>
    /// is written in both modes.
    /// </param>
    /// <param name="scale">The scale in hundredths of the size of the model, from 0 to <see cref="MaxScale"/>; read only when the flags are scalable.</param>
    /// <returns>The new OCB.</returns>
    public static short Encode(short previous, StaticMeshFlags flags, int scale)
    {
        ushort kept = (ushort)(previous & ~(ushort)StaticMeshFlags.All);
        ushort ocb = 0;

        if ((flags & StaticMeshFlags.SpecificShatter) != 0)
            ocb |= (ushort)StaticMeshFlags.SpecificShatter;

        if ((flags & StaticMeshFlags.Scalable) != 0)
            ocb |= (ushort)((ushort)StaticMeshFlags.Scalable + ScaleStep * scale);
        else
            ocb |= (ushort)(flags & StandardFlags);

        return (short)(ocb | kept);
    }
}
