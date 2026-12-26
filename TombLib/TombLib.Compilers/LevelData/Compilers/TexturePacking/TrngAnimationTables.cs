#nullable enable

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

namespace TombLib.LevelData.Compilers.TexturePacking;

/// <summary>The tables of TRNG for animated textures, which overwrite other data of the engine when a level has more entries.</summary>
internal static class TrngAnimationTables
{
    /// <summary>The most sequences that change frames.</summary>
    public const int MaxFrameSequences = 1024;

    /// <summary>The most textures that the header can give the number of their set.</summary>
    public const int MaxNumberedTextures = 2048;

    /// <summary>Leaves out the last sequences that change frames when the engine has no room for them, so that they stand still.</summary>
    /// <param name="sequences">The sequences, those that scroll first and the parts of frames last.</param>
    /// <param name="reportWarning">Takes the warning about them.</param>
    /// <returns>The sequences to write.</returns>
    public static List<AnimatedSequence> Fit(IReadOnlyList<AnimatedSequence> sequences, Action<string> reportWarning)
    {
        int scrollingTextures = sequences.Where(static sequence => sequence.Origin.IsUvRotate).Sum(static sequence => sequence.Frames.Count);
        int count = sequences.Count(static sequence => !sequence.Origin.IsUvRotate);
        int room = Math.Clamp(MaxNumberedTextures - scrollingTextures, 0, MaxFrameSequences);

        if (count > room)
        {
            reportWarning("Level has " + count + " sequences of animated textures that change frames, but TRNG has room for " + room + ". The last " + (count - room)
                + " stand still. Every part of an animated texture that a group texturing tool made counts as a sequence.");
        }

        return [.. sequences.SkipLast(Math.Max(count - room, 0))];
    }

    /// <summary>
    /// Gets the textures that need the number of their set in the header. The engine finds the set of a sequence that changes frames by its first texture, so the others are left out when there are more
    /// than <see cref="MaxNumberedTextures"/>.
    /// </summary>
    /// <param name="sequences">The set of each sequence with its texture infos.</param>
    /// <returns>Each texture info with its set.</returns>
    public static IEnumerable<(ushort Texture, AnimatedTextureSet Set)> FindNumberedTextures(IReadOnlyCollection<KeyValuePair<AnimatedTextureSet, ReadOnlyCollection<ushort>>> sequences)
    {
        bool fits = sequences.Sum(static sequence => sequence.Value.Count) <= MaxNumberedTextures;

        return sequences
            .SelectMany(sequence => sequence.Value.Take(fits || sequence.Key.IsUvRotate ? int.MaxValue : 1).Select(texture => (texture, sequence.Key)))
            .Take(MaxNumberedTextures);
    }
}
