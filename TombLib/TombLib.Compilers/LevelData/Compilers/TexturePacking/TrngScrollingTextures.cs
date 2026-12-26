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

    /// <summary>Makes an animation of one plain texture for each set that scrolls, but that the level only shows additive or mirrored. No face shows that texture.</summary>
    /// <param name="animations">The animations that the faces of the level show.</param>
    /// <param name="counter">Numbers the texture infos.</param>
    /// <returns>The new animations.</returns>
    public static List<TextureAnimation> CreatePlainAnimations(IReadOnlyList<TextureAnimation> animations, TexInfoCounter counter)
    {
        List<TextureAnimation> result = [];

        foreach (var set in animations.Where(static animation => animation.Origin.IsUvRotate).GroupBy(static animation => animation.Origin, ReferenceEqualityComparer.Instance))
        {
            if (!set.All(static animation => IsPassedOver(animation.ToSequence())))
                continue;

            ChildTextureArea frame = set.First().Frames.First();
            ParentTextureArea parent = set.First().Areas.Parents.First(area => area.Children.Contains(frame));

            var plainParent = new ParentTextureArea(parent.Area, parent.Texture, parent.Destination) { IsScrolled = true };
            plainParent.AddChild(GetPlainArea(frame, parent.Texture), false).TexInfoIndex = counter.Take();

            var plainAnimation = new TextureAnimation(set.First().Origin, new TextureAreaCollection(TexInfoLookupRules.Classic), false);
            plainAnimation.Areas.Add(plainParent);
            result.Add(plainAnimation);
        }

        return result;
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

    // The area of a frame, neither additive nor mirrored.
    private static TextureArea GetPlainArea(ChildTextureArea frame, Texture texture)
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
}
