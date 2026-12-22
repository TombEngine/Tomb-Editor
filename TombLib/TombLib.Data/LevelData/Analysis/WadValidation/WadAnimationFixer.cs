#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using TombLib.Wad;
using TombLib.Wad.Catalog;

namespace TombLib.LevelData.Analysis.WadValidation;

/// <summary>What <see cref="WadAnimationFixer"/> repairs in an animation.</summary>
[Flags]
public enum WadAnimationFixes
{
    /// <summary>Nothing.</summary>
    None = 0,

    /// <summary>An end frame past the frames of the key frames moves to the last frame.</summary>
    EndFrame = 1 << 0,

    /// <summary>A next animation that the moveable does not have becomes one that it has.</summary>
    NextAnimation = 1 << 1,

    /// <summary>A next frame past the end of the next animation moves to its end frame.</summary>
    NextFrame = 1 << 2,

    /// <summary>A range of a state change past the frames of the animation is cut at the last frame, and a low frame after the high frame moves to it.</summary>
    StateChangeRanges = 1 << 3,

    /// <summary>A next animation of a state change that the moveable does not have becomes its last animation.</summary>
    StateChangeNextAnimation = 1 << 4,

    /// <summary>A next frame of a state change past the end of its next animation moves to the end frame.</summary>
    StateChangeNextFrame = 1 << 5,

    /// <summary>The name becomes the name of the animation in the catalog of the game version.</summary>
    Name = 1 << 6
}

/// <summary>
/// Repairs the links and the frame ranges of the animations of a moveable that break the rules of <see cref="WadAnimationRules"/>, for the Animation Fixer of the animation editor and the
/// command that does the same.
/// </summary>
public static class WadAnimationFixer
{
    /// <summary>Repairs animations.</summary>
    /// <param name="animations">Every animation of the moveable. The ones of <paramref name="indices"/> are changed in place, with their dispatches.</param>
    /// <param name="indices">The indices of the animations to repair.</param>
    /// <param name="fixes">What to repair.</param>
    /// <param name="gameVersion">The game version of the wad, whose catalog names the animations.</param>
    /// <param name="moveableId">The slot of the moveable.</param>
    /// <returns>The indices of the animations that changed, in the order of <paramref name="indices"/>.</returns>
    /// <remarks>The end frames are repaired before the links, because a link may lead to an animation whose end frame moves.</remarks>
    public static IReadOnlyList<int> Fix(IReadOnlyList<WadAnimation> animations, IReadOnlyList<int> indices, WadAnimationFixes fixes, TRVersion.Game gameVersion, uint moveableId)
    {
        var changed = new HashSet<int>();

        foreach (int index in indices)
        {
            if (fixes.HasFlag(WadAnimationFixes.EndFrame) && FixEndFrame(animations[index]))
                _ = changed.Add(index);
        }

        foreach (int index in indices)
        {
            var animation = animations[index];
            bool fixedLinks = FixLinks(animation, animations, fixes);
            bool fixedStateChanges = FixStateChanges(animation, animations, fixes);
            bool fixedName = fixes.HasFlag(WadAnimationFixes.Name) && FixName(animation, TrCatalog.GetAnimationName(gameVersion, moveableId, (uint)index));

            if (fixedLinks || fixedStateChanges || fixedName)
                _ = changed.Add(index);
        }

        return [.. indices.Where(changed.Contains)];
    }

    private static bool FixEndFrame(WadAnimation animation)
    {
        int last = Math.Max(animation.GetRealNumberOfFrames() - 1, 0);

        if (!WadAnimationRules.IsEndFramePastFrames(animation) || animation.EndFrame == last)
            return false;

        animation.EndFrame = (ushort)last;

        return true;
    }

    private static bool FixLinks(WadAnimation animation, IReadOnlyList<WadAnimation> animations, WadAnimationFixes fixes)
    {
        bool changed = false;

        if (fixes.HasFlag(WadAnimationFixes.NextAnimation) && WadAnimationRules.IsNextAnimationMissing(animation, animations.Count))
        {
            animation.NextAnimation = (ushort)(animation.NextAnimation % animations.Count);
            changed = true;
        }

        if (fixes.HasFlag(WadAnimationFixes.NextFrame)
            && !WadAnimationRules.IsNextAnimationMissing(animation, animations.Count)
            && WadAnimationRules.IsNextFramePastEnd(animation, animations[animation.NextAnimation]))
        {
            animation.NextFrame = animations[animation.NextAnimation].EndFrame;
            changed = true;
        }

        return changed;
    }

    private static bool FixStateChanges(WadAnimation animation, IReadOnlyList<WadAnimation> animations, WadAnimationFixes fixes)
    {
        int frames = animation.GetRealNumberOfFrames();
        bool changed = false;

        foreach (var dispatch in animation.StateChanges.SelectMany(static change => change.Dispatches))
        {
            if (fixes.HasFlag(WadAnimationFixes.StateChangeRanges))
            {
                if (WadAnimationRules.IsHighFramePastFrames(dispatch, animation))
                {
                    dispatch.OutFrame = (ushort)Math.Max(frames - 1, 0);
                    changed = true;
                }

                if (WadAnimationRules.IsLowFrameAfterHighFrame(dispatch))
                {
                    dispatch.InFrame = dispatch.OutFrame;
                    changed = true;
                }
            }

            if (fixes.HasFlag(WadAnimationFixes.StateChangeNextAnimation) && WadAnimationRules.IsNextAnimationMissing(dispatch, animations.Count))
            {
                dispatch.NextAnimation = (ushort)(animations.Count - 1);
                changed = true;
            }

            if (fixes.HasFlag(WadAnimationFixes.StateChangeNextFrame)
                && !WadAnimationRules.IsNextAnimationMissing(dispatch, animations.Count)
                && WadAnimationRules.IsNextFramePastEnd(dispatch, animations[dispatch.NextAnimation]))
            {
                dispatch.NextLowFrame = animations[dispatch.NextAnimation].EndFrame;
                changed = true;
            }
        }

        return changed;
    }

    private static bool FixName(WadAnimation animation, string name)
    {
        if (animation.Name == name)
            return false;

        animation.Name = name;

        return true;
    }
}
