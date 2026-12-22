#nullable enable

using System;
using System.Linq;

namespace TombLib.Wad.AnimationEditing;

/// <summary>
/// Splits an animation in two at a key frame, which both parts have. Each part gets what belongs to its frames: its end frame, its velocities, its commands and its part of the ranges of the
/// state changes.
/// </summary>
public static class AnimationSplit
{
    /// <summary>The fewest key frames of an animation that can be split: one before and one after the key frame of the split.</summary>
    public const int MinKeyFrames = 3;

    /// <summary>What the name of the second part has after the name of the animation, unless the user names it.</summary>
    public const string SecondNameSuffix = " - splitted";

    /// <summary>Gets the game frame that an animation is split at.</summary>
    /// <param name="animation">The animation before the split.</param>
    /// <param name="keyFrame">The key frame of the split.</param>
    /// <returns>The game frame of the key frame. A broken wad can have a frame rate of zero; every key frame counts as one game frame then.</returns>
    public static int GetCut(WadAnimation animation, int keyFrame)
        => keyFrame * Math.Max((int)animation.FrameRate, 1);

    /// <summary>Splits an animation at a key frame.</summary>
    /// <param name="animation">The animation, with commands and dispatches of its own; it becomes the first part.</param>
    /// <param name="keyFrame">The key frame of the split, neither the first nor the last one.</param>
    /// <param name="second">A copy of <paramref name="animation"/> that shares no command and no dispatch with it; it becomes the second part.</param>
    /// <remarks>
    /// The position and jump commands and the others without a frame run when an animation ends, so they go to the second part. Neither part leads to the other yet: the first part keeps the
    /// next animation that it had (<see cref="Link"/>).
    /// </remarks>
    public static void Divide(WadAnimation animation, int keyFrame, WadAnimation second)
    {
        int cut = GetCut(animation, keyFrame);
        int count = animation.KeyFrames.Count;
        int end = Math.Max((int)animation.EndFrame, 1);
        float amount = Math.Min(cut / (float)end, 1.0f);

        float velocity = float.Lerp(animation.StartVelocity, animation.EndVelocity, amount);
        float lateralVelocity = float.Lerp(animation.StartLateralVelocity, animation.EndLateralVelocity, amount);

        animation.KeyFrames.RemoveRange(keyFrame + 1, count - keyFrame - 1);
        animation.EndFrame = (ushort)Math.Min(animation.EndFrame, cut);
        animation.EndVelocity = velocity;
        animation.EndLateralVelocity = lateralVelocity;
        _ = animation.AnimCommands.RemoveAll(command => !command.FrameBased || command.Parameter1 > cut);

        second.KeyFrames.RemoveRange(0, keyFrame);

        // An animation that ended before the split leaves the second part without a frame that it played, so the part plays all of its frames.
        second.EndFrame = (ushort)(second.EndFrame > cut ? second.EndFrame - cut : GameFrameMap.LastFrame(second.KeyFrames.Count, second.FrameRate));
        second.StartVelocity = velocity;
        second.StartLateralVelocity = lateralVelocity;
        _ = second.AnimCommands.RemoveAll(command => command.FrameBased && command.Parameter1 <= cut);

        foreach (var command in second.AnimCommands.Where(static command => command.FrameBased))
            command.Parameter1 -= (short)cut;

        foreach (var change in animation.StateChanges)
        {
            _ = change.Dispatches.RemoveAll(dispatch => dispatch.InFrame > cut);

            foreach (var dispatch in change.Dispatches)
                dispatch.OutFrame = (ushort)Math.Min(dispatch.OutFrame, cut);
        }

        foreach (var change in second.StateChanges)
        {
            _ = change.Dispatches.RemoveAll(dispatch => dispatch.OutFrame <= cut);

            foreach (var dispatch in change.Dispatches)
            {
                dispatch.InFrame = (ushort)Math.Max(dispatch.InFrame - cut, 0);
                dispatch.OutFrame -= (ushort)cut;
            }
        }

        _ = animation.StateChanges.RemoveAll(static change => change.Dispatches.Count == 0);
        _ = second.StateChanges.RemoveAll(static change => change.Dispatches.Count == 0);
    }

    /// <summary>Makes the first part of a split lead to the second part, so the two play as the animation did.</summary>
    /// <param name="first">The first part.</param>
    /// <param name="secondIndex">The index of the second part.</param>
    /// <remarks>The second part starts at its second game frame, because its first one is the last one of the first part, and nothing is blended between the two.</remarks>
    public static void Link(WadAnimation first, int secondIndex)
    {
        first.NextAnimation = (ushort)secondIndex;
        first.NextFrame = 1;
        first.BlendFrameCount = 0;
    }

    /// <summary>Moves the links of an animation that lead to a frame after the split to the second part.</summary>
    /// <param name="animation">The animation whose links follow.</param>
    /// <param name="firstIndex">The index of the animation that was split.</param>
    /// <param name="secondIndex">The index of the second part.</param>
    /// <param name="cut">The game frame of the split in the animation before it (<see cref="GetCut"/>).</param>
    /// <returns><see langword="true"/> when a link changed.</returns>
    public static bool MoveLinks(WadAnimation animation, int firstIndex, int secondIndex, int cut)
    {
        bool changed = false;

        if (animation.NextAnimation == firstIndex && animation.NextFrame > cut)
        {
            animation.NextAnimation = (ushort)secondIndex;
            animation.NextFrame -= (ushort)cut;
            changed = true;
        }

        foreach (var dispatch in animation.StateChanges.SelectMany(static change => change.Dispatches).Where(dispatch => dispatch.NextAnimation == firstIndex))
        {
            if (dispatch.NextLowFrame > cut)
            {
                dispatch.NextAnimation = (ushort)secondIndex;
                dispatch.NextLowFrame -= (ushort)cut;
                dispatch.NextHighFrame = (ushort)Math.Max(dispatch.NextHighFrame - cut, 0);
                changed = true;
            }
            else if (dispatch.NextHighFrame > cut)
            {
                // The frames that a range leads to are in one animation: it ends at the split.
                dispatch.NextHighFrame = (ushort)cut;
                changed = true;
            }
        }

        return changed;
    }
}
