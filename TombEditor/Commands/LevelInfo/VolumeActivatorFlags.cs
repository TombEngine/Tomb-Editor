#nullable enable

using System.Collections.Generic;
using System.Linq;
using TombLib.LevelData;

namespace TombEditor.Commands.LevelInfo;

/// <summary>Turns the activator flags of a volume event set into the activators that the answers name, and back.</summary>
internal static class VolumeActivatorFlags
{
    private static readonly (VolumeActivators Flag, VolumeActivator Activator)[] s_pairs =
    [
        (VolumeActivators.Player, VolumeActivator.Player),
        (VolumeActivators.NPCs, VolumeActivator.Npcs),
        (VolumeActivators.OtherMoveables, VolumeActivator.OtherMoveables),
        (VolumeActivators.Statics, VolumeActivator.Statics),
        (VolumeActivators.Flybys, VolumeActivator.Flybys),
        (VolumeActivators.PhysicalObjects, VolumeActivator.PhysicalObjects)
    ];

    /// <summary>Lists the activators of a set of flags.</summary>
    /// <param name="flags">The flags.</param>
    /// <returns>The activators, in the order of the flags.</returns>
    public static IReadOnlyList<VolumeActivator> ToActivators(VolumeActivators flags)
        => [.. s_pairs.Where(pair => (flags & pair.Flag) != 0).Select(static pair => pair.Activator)];

    /// <summary>Gives the flags of activators.</summary>
    /// <param name="activators">The activators.</param>
    /// <returns>The flags.</returns>
    public static VolumeActivators ToFlags(IEnumerable<VolumeActivator> activators)
        => activators.Aggregate(VolumeActivators.None, static (flags, activator) => flags | s_pairs.First(pair => pair.Activator == activator).Flag);
}
