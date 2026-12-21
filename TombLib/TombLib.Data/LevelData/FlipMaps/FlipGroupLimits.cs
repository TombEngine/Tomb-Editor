#nullable enable

namespace TombLib.LevelData.FlipMaps;

/// <summary>
/// The flip groups (flip maps) that the rooms of a level can use. A flip room swaps with its base room when a trigger turns its group on; the group is a number from 0.
/// </summary>
/// <remarks>
/// The room options panel of the editor offers the groups 0 to 254 in Tomb Engine and 0 to 14 in the other engines. The TRX compiler writes groups 0 to 9 only and warns about higher ones
/// when the level uses the flip groups of TRX (<c>LevelData/Compilers/Trx.cs</c>, <c>GetRoomAlternateGroup</c>).
/// </remarks>
public static class FlipGroupLimits
{
    /// <summary>The highest group in Tomb Engine.</summary>
    public const int TombEngineMaxGroup = byte.MaxValue - 1;

    /// <summary>The highest group in the classic engines and TRNG.</summary>
    public const int ClassicMaxGroup = 14;

    /// <summary>The highest group that the TRX compiler writes when the level uses the flip groups of TRX.</summary>
    public const int TrxMaxGroup = 9;

    /// <summary>Gives the highest flip group of a level.</summary>
    /// <param name="settings">The settings of the level.</param>
    /// <returns>The highest group.</returns>
    public static int MaxGroup(LevelSettings settings)
    {
        if (settings.GameVersion == TRVersion.Game.TombEngine)
            return TombEngineMaxGroup;

        return settings.GameVersion.IsTRX() && settings.TrxUseAlternateGroups ? TrxMaxGroup : ClassicMaxGroup;
    }
}
