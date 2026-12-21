#nullable enable

using Nickelony.Toolkit.Commands;
using System;
using System.Linq;
using TombLib.LevelData;
using TombLib.LevelData.ObjectProperties;

namespace TombEditor.Commands.Objects;

/// <summary>
/// The flags of a static mesh in TRNG by the names that <c>objects.edit</c> takes and <c>objects.get</c> answers, over the bit layout of <see cref="NgStaticMeshOcb"/>.
/// </summary>
internal static class NgStaticFlagValues
{
    // The ten flags that share their bits with the scale, with the argument that sets each.
    private static readonly (StaticMeshFlags Flag, Func<NgStaticFlagsEdit, bool?> Given)[] s_standard =
    [
        (StaticMeshFlags.DisableCollision, static edit => edit.DisableCollision),
        (StaticMeshFlags.GlassTrasparency, static edit => edit.GlassTransparency),
        (StaticMeshFlags.IceTrasparency, static edit => edit.IceTransparency),
        (StaticMeshFlags.DamageLaraOnCollision, static edit => edit.DamageLara),
        (StaticMeshFlags.BurnLaraOnCollision, static edit => edit.BurnLara),
        (StaticMeshFlags.ExplodeKillingOnCollision, static edit => edit.ExplodeKilling),
        (StaticMeshFlags.PoisonLaraOnCollision, static edit => edit.PoisonLara),
        (StaticMeshFlags.HugeCollision, static edit => edit.HugeCollision),
        (StaticMeshFlags.HardShatter, static edit => edit.HardShatter),
        (StaticMeshFlags.EnableHeavyTriggerOnCollision, static edit => edit.HeavyTrigger)
    ];

    /// <summary>Reads the flags of an OCB. The ten flags that share their bits with the scale read as off while the mesh is scalable.</summary>
    /// <param name="ocb">The OCB.</param>
    /// <returns>The flags.</returns>
    public static NgStaticFlags Read(short ocb)
    {
        bool scalable = NgStaticMeshOcb.Has(ocb, StaticMeshFlags.Scalable);

        bool Standard(StaticMeshFlags flag)
            => !scalable && NgStaticMeshOcb.Has(ocb, flag);

        return new NgStaticFlags(
            Standard(StaticMeshFlags.DisableCollision),
            Standard(StaticMeshFlags.GlassTrasparency),
            Standard(StaticMeshFlags.IceTrasparency),
            Standard(StaticMeshFlags.DamageLaraOnCollision),
            Standard(StaticMeshFlags.BurnLaraOnCollision),
            Standard(StaticMeshFlags.ExplodeKillingOnCollision),
            Standard(StaticMeshFlags.PoisonLaraOnCollision),
            Standard(StaticMeshFlags.HugeCollision),
            Standard(StaticMeshFlags.HardShatter),
            Standard(StaticMeshFlags.EnableHeavyTriggerOnCollision),
            NgStaticMeshOcb.Has(ocb, StaticMeshFlags.SpecificShatter),
            scalable,
            scalable ? NgStaticMeshOcb.ScaleOf(ocb) : null);
    }

    /// <summary>Writes the flags that an edit gives into an OCB; a flag that is left out keeps its value.</summary>
    /// <param name="ocb">The OCB before.</param>
    /// <param name="edit">The flags to set.</param>
    /// <returns>The new OCB.</returns>
    /// <exception cref="CommandInvalidArgumentsException">The scale is out of range or missing for a mesh that becomes scalable, or a flag is given that the scale takes the bits of.</exception>
    public static short Apply(short ocb, NgStaticFlagsEdit edit)
    {
        bool wasScalable = NgStaticMeshOcb.Has(ocb, StaticMeshFlags.Scalable);
        bool scalable = edit.Scalable ?? (edit.Scale is not null || wasScalable);

        if (edit.Scale is { } scale && (scale < 0 || scale > NgStaticMeshOcb.MaxScale))
            throw new CommandInvalidArgumentsException($"The scale {scale} is out of range; give from 0 to {NgStaticMeshOcb.MaxScale} hundredths of the size of the model (100 is its size).");

        if (edit.Scale is not null && !scalable)
            throw new CommandInvalidArgumentsException("A scale needs a scalable mesh; leave out scalable: false, or the scale.");

        if (scalable && !wasScalable && edit.Scale is null)
            throw new CommandInvalidArgumentsException("Give scale with scalable: true, in hundredths of the size of the model (100 is its size).");

        if (scalable && s_standard.Any(entry => entry.Given(edit) is not null))
        {
            throw new CommandInvalidArgumentsException(
                "The mesh is scalable, and its scale takes the bits of disableCollision, glassTransparency, iceTransparency, damageLara, burnLara, explodeKilling, poisonLara, hugeCollision, " +
                "hardShatter and heavyTrigger; give scalable: false to set them.");
        }

        var flags = StaticMeshFlags.None;

        if (edit.SpecificShatter ?? NgStaticMeshOcb.Has(ocb, StaticMeshFlags.SpecificShatter))
            flags |= StaticMeshFlags.SpecificShatter;

        if (scalable)
            return NgStaticMeshOcb.Encode(ocb, flags | StaticMeshFlags.Scalable, edit.Scale ?? NgStaticMeshOcb.ScaleOf(ocb));

        // The bits of a mesh that stops being scalable held its scale, so the flags that are left out are off.
        foreach ((StaticMeshFlags flag, Func<NgStaticFlagsEdit, bool?> given) in s_standard)
        {
            if (given(edit) ?? (!wasScalable && NgStaticMeshOcb.Has(ocb, flag)))
                flags |= flag;
        }

        return NgStaticMeshOcb.Encode(ocb, flags, 0);
    }
}
