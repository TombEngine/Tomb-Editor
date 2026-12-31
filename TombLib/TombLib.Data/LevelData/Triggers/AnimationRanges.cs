#nullable enable

using System.Collections.Generic;
using System.Linq;

namespace TombLib.LevelData.Triggers;

/// <summary>
/// The animated texture sets of a TRNG level in the order in which the triggers count them as animation ranges: first the sets that scroll, then the others, each group in the order of the level. A set
/// that no face shows counts too.
/// </summary>
public static class AnimationRanges
{
    /// <summary>The most sets that the engine has settings and numbers for.</summary>
    public const int Capacity = 40;

    /// <summary>Lists the sets of a level in the order of their numbers. A list with more than <see cref="Capacity"/> sets does not fit into the level file.</summary>
    /// <param name="settings">The settings of the level.</param>
    /// <returns>The sets without those of videos, which only Tomb Engine has.</returns>
    public static IReadOnlyList<AnimatedTextureSet> Of(LevelSettings settings)
        => [.. settings.AnimatedTextureSets.Where(static set => set.AnimationType != AnimatedTextureAnimationType.Video).OrderBy(static set => !set.IsUvRotate)];

    /// <summary>Adds the name of its set to the text of each number that has one.</summary>
    /// <param name="settings">The settings of the level.</param>
    /// <param name="numbers">The numbers, which begin at 0, with their texts.</param>
    /// <returns>All the numbers in their order.</returns>
    internal static IEnumerable<TriggerParameterUshort> Name(LevelSettings settings, IEnumerable<TriggerParameterUshort> numbers)
    {
        IReadOnlyList<AnimatedTextureSet> ranges = Of(settings);

        return numbers.Select(number => number.Key < ranges.Count ? new TriggerParameterUshort(number.Key, number.Name + ": " + ranges[number.Key]) : number);
    }
}
