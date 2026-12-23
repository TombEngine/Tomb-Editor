#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using TombLib.LevelData.LevelOptions;

namespace TombLib.LevelData.Engines;

/// <summary>Which options of the level settings do anything in an engine. The level settings window turns the others off or hides them, and the commands refuse them.</summary>
public sealed record OptionRules
{
    /// <summary>The highest padding of the textures that the level settings take, in pixels, in every engine.</summary>
    public const int MaxTexturePadding = 128;

    /// <summary>Gets the sample rates that the level settings offer for a custom sample rate, in every engine.</summary>
    public static IReadOnlyList<int> SampleRates { get; } = [11025, 22050, 44100, 48000];

    /// <summary>Gets the options that do something.</summary>
    public required IReadOnlyList<LevelOption> Used { get; init; }

    /// <summary>Gets the options that do nothing, in the order of the enumeration.</summary>
    public IReadOnlyList<LevelOption> Unused
        => [.. Enum.GetValues<LevelOption>().Where(option => !IsUsed(option))];

    /// <summary>Tells whether an option does something.</summary>
    /// <param name="option">The option.</param>
    /// <returns><see langword="true"/> for the options of <see cref="Used"/>.</returns>
    public bool IsUsed(LevelOption option)
        => Used.Contains(option);
}
