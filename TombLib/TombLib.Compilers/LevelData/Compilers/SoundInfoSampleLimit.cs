#nullable enable

using System;
using TombLib.Wad;

namespace TombLib.LevelData.Compilers;

/// <summary>
/// The most samples that one sound info can have in a compiled level. Every engine reads the sample count of a sound info from four bits of its
/// characteristics, so the limit is the same for the classic engines and TombEngine.
/// </summary>
public static class SoundInfoSampleLimit
{
    /// <summary>The most samples of one sound info.</summary>
    public const int MaxSamples = 0x0F;

    /// <summary>Checks that a sound info has no more samples than a compiled level can hold.</summary>
    /// <param name="soundInfo">The sound info.</param>
    /// <exception cref="InvalidOperationException">The sound info has more than <see cref="MaxSamples"/> samples; the message names it, its count and the limit.</exception>
    public static void Check(WadSoundInfo soundInfo)
    {
        int count = soundInfo.Samples.Count;

        if (count <= MaxSamples)
            return;

        throw new InvalidOperationException(
            "Sound info #" + soundInfo.Id + " '" + soundInfo.Name + "' has " + count + " samples, but a sound info can have at most " + MaxSamples + ". " +
            "Remove " + (count - MaxSamples) + " of its samples in SoundTool or in its sound catalog.");
    }
}
