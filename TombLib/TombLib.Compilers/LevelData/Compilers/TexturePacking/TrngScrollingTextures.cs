#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using TombLib.Utils;

namespace TombLib.LevelData.Compilers.TexturePacking;

/// <summary>
/// What TRNG needs from the sequences of a set that scrolls. It passes over a sequence with an additive or a mirrored frame, and scrolls all such frames of the set together with the first plain sequence
/// of the set. Without a plain sequence they stand still.
/// </summary>
internal static class TrngScrollingTextures
{
    /// <summary>The most textures that the engine scrolls together.</summary>
    public const int Capacity = 16;

    // The engine tests this bit of the blend mode, which other modes than the additive one have too.
    private const int AdditiveBit = 2;

    /// <summary>Gets a frame that makes a plain sequence for a set whose sequences are all passed over.</summary>
    /// <param name="sequences">The sequences of one set that scrolls.</param>
    /// <returns>A frame of the set to make it from (see <see cref="PlainAreaOf"/>), or <see langword="null"/> when the set has a plain sequence.</returns>
    public static ChildTextureArea? FindFrameForPlainSequence(IEnumerable<AnimatedSequence> sequences)
        => sequences.All(IsPassedOver) ? sequences.First().Frames[0] : null;

    /// <summary>Gets the area of a frame, neither additive nor mirrored.</summary>
    /// <param name="frame">The frame.</param>
    /// <param name="texture">The texture of the frame.</param>
    /// <returns>The area.</returns>
    public static TextureArea PlainAreaOf(ChildTextureArea frame, Texture texture)
    {
        Rectangle2 area = frame.GetRect();

        return new TextureArea
        {
            Texture = texture,
            TexCoord0 = area.TopLeft,
            TexCoord1 = area.TopRight,
            TexCoord2 = area.BottomRight,
            TexCoord3 = area.BottomLeft
        };
    }

    /// <summary>
    /// Leaves out the frames that the engine has no room for, so that they stand still, and puts a sequence at the end that the engine does not pass over, because it does not look for the end of the list
    /// after such a sequence.
    /// </summary>
    /// <param name="sequences">The sequences, those that scroll first; each set that scrolls has a plain one.</param>
    /// <param name="reportWarning">Takes a warning for each set that loses frames.</param>
    /// <returns>The sequences to write.</returns>
    public static List<AnimatedSequence> Fit(IReadOnlyList<AnimatedSequence> sequences, Action<string> reportWarning)
    {
        var frames = sequences.ToDictionary(static sequence => sequence, static sequence => sequence.Frames, ReferenceEqualityComparer.Instance);

        foreach (var set in sequences.Where(static sequence => sequence.Origin.IsUvRotate).GroupBy(static sequence => sequence.Origin, ReferenceEqualityComparer.Instance))
        {
            AnimatedSequence[] plain = [.. set.Where(static sequence => !IsPassedOver(sequence))];
            AnimatedSequence[] together = [plain[0], .. set.Where(static sequence => IsPassedOver(sequence) && !ScrollsAlone(sequence))];
            int count = together.Sum(static sequence => sequence.Frames.Count);
            int room = Capacity;

            foreach (AnimatedSequence sequence in together)
            {
                frames[sequence] = [.. sequence.Frames.Take(room)];
                room -= frames[sequence].Count;
            }

            foreach (AnimatedSequence sequence in set.Except(together))
                frames[sequence] = [.. sequence.Frames.Take(Capacity)];

            if (count > Capacity)
            {
                reportWarning("The animated texture set '" + plain[0].Origin + "' has " + count + " textures to scroll in this level, but TRNG has room for " + Capacity
                    + ". The others stand still. Each frame counts again where a face shows it additive or mirrored.");
            }
        }

        List<AnimatedSequence> result = [.. sequences.Where(sequence => frames[sequence].Count > 0).Select(sequence => sequence with { Frames = frames[sequence] })];

        if (result.Count > 0 && result[^1].Origin.IsUvRotate && IsPassedOver(result[^1]))
        {
            int last = result.FindLastIndex(static sequence => !IsPassedOver(sequence));

            result.Add(result[last]);
            result.RemoveAt(last);
        }

        return result;
    }

    private static bool IsPassedOver(AnimatedSequence sequence)
        => IsAdditive(sequence) || sequence.Frames.Any(static frame => ((int)TextureExtensions.GetTextureShapeType(frame.RelCoord, frame.IsForTriangle) & 1) != 0);

    private static bool IsAdditive(AnimatedSequence sequence)
        => sequence.Frames.Any(static frame => ((int)frame.BlendMode & AdditiveBit) != 0);

    // The engine keeps the additive textures of a river apart from the others.
    private static bool ScrollsAlone(AnimatedSequence sequence)
        => sequence.Origin.AnimationType == AnimatedTextureAnimationType.RiverRotate && IsAdditive(sequence);
}
