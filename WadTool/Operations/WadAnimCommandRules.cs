#nullable enable

using System.Collections.Generic;
using TombLib.LevelData;
using TombLib.LevelData.Engines;
using TombLib.Wad;

namespace WadTool.Operations;

/// <summary>
/// What the animation command editor offers for a game version: the types, and the conditions of a sound and of an effect.
/// </summary>
internal static class WadAnimCommandRules
{
    /// <summary>Gets the types of command that a game version has.</summary>
    /// <param name="version">The game version of the wad.</param>
    /// <returns>The types, in the order of the editor.</returns>
    public static IReadOnlyList<WadAnimCommandType> Types(TRVersion.Game version)
        => EngineSpec.OfOrUnknown(version).Wads.AnimCommands;

    /// <summary>Gets the environments in which a sound of a game version can play.</summary>
    /// <param name="version">The game version of the wad.</param>
    /// <returns>The environments; quicksand and underwater are only for TombEngine.</returns>
    public static IReadOnlyList<WadSoundEnvironmentType> SoundConditions(TRVersion.Game version)
        => EngineSpec.OfOrUnknown(version).Wads.SoundConditions;

    /// <summary>Gets whether an effect of a game version can be tied to a foot.</summary>
    /// <param name="version">The game version of the wad.</param>
    /// <returns><see langword="false"/> for TombEngine, whose effects always play.</returns>
    public static bool HasFootConditions(TRVersion.Game version)
        => EngineSpec.OfOrUnknown(version).Wads.HasFootConditions;
}
