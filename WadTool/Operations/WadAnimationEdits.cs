#nullable enable

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using TombLib.Wad;

namespace WadTool.Operations;

/// <summary>The parameters of an animation that a command changes; a <see langword="null"/> member keeps the value.</summary>
/// <param name="Name">The name.</param>
/// <param name="FrameRate">The game frames per key frame, from 1 to 255.</param>
/// <param name="EndFrame">The last game frame, from 0 to 32767.</param>
/// <param name="StateId">The state, from 0 to 65535.</param>
/// <param name="NextAnimation">The index of the next animation.</param>
/// <param name="NextFrame">The frame of the next animation, from 0 to 65535.</param>
/// <param name="StartVelocity">The forward velocity (along the facing direction) at the start.</param>
/// <param name="EndVelocity">The forward velocity (along the facing direction) at the end.</param>
/// <param name="StartLateralVelocity">The lateral (sideways) velocity at the start.</param>
/// <param name="EndLateralVelocity">The lateral (sideways) velocity at the end.</param>
/// <param name="BlendFrameCount">The blend frames, from 0 to 65535.</param>
public sealed record AnimationChanges(
    string? Name,
    int? FrameRate,
    int? EndFrame,
    int? StateId,
    int? NextAnimation,
    int? NextFrame,
    float? StartVelocity,
    float? EndVelocity,
    float? StartLateralVelocity,
    float? EndLateralVelocity,
    int? BlendFrameCount);

/// <summary>
/// The edits of the animation list of a moveable that the animation editor makes, without the editor: add, copy and delete an animation and change its parameters. Every edit makes a new
/// instance of the moveable (<see cref="WadObjectEdits.CopyMoveable"/>) and a new instance of each animation that it changes, so the instances in the wad and in the undo history stay as they were.
/// </summary>
internal static class WadAnimationEdits
{
    /// <summary>The largest end frame that the animation editor accepts.</summary>
    public const int MaxEndFrame = 32767;

    /// <summary>Computes the fingerprint of the animation list of a moveable: what the indices name.</summary>
    /// <param name="moveable">The moveable.</param>
    /// <returns>Sixteen hexadecimal digits.</returns>
    public static string Fingerprint(WadMoveable moveable)
    {
        var text = new StringBuilder();

        _ = text.Append(moveable.Animations.Count).Append(';');

        foreach (var animation in moveable.Animations)
            _ = text.Append(animation.Name).Append('\u0001').Append(animation.KeyFrames.Count.ToString(CultureInfo.InvariantCulture)).Append(';');

        return WadObjectEdits.Fingerprint(text.ToString());
    }

    /// <summary>Checks a fingerprint that a command was given.</summary>
    /// <param name="moveable">The moveable.</param>
    /// <param name="fingerprint">The fingerprint, or <see langword="null"/> when the command was given none.</param>
    /// <exception cref="InvalidOperationException">The list changed since the fingerprint was taken.</exception>
    public static void RequireFingerprint(WadMoveable moveable, string? fingerprint)
    {
        if (fingerprint is not null && !string.Equals(fingerprint, Fingerprint(moveable), StringComparison.Ordinal))
            throw new InvalidOperationException("The animations of " + moveable.Id.TypeId + " changed since they were listed: list them again with animations.list.");
    }

    /// <summary>Checks an index of an animation.</summary>
    /// <param name="moveable">The moveable.</param>
    /// <param name="index">The index.</param>
    /// <exception cref="ArgumentException">The moveable has no animation with the index.</exception>
    public static void RequireIndex(WadMoveable moveable, int index)
    {
        if (index < 0 || index >= moveable.Animations.Count)
            throw new ArgumentException("The moveable has no animation " + index + "; it has " + moveable.Animations.Count + ".");
    }

    /// <summary>Copies an animation with state changes and dispatches of its own.</summary>
    /// <param name="animation">The animation.</param>
    /// <returns>The copy, which shares nothing that an edit changes with the original.</returns>
    /// <remarks><see cref="WadStateChange.Clone"/> copies the list of the dispatches but keeps the instances, so a change of a dispatch of its copy would change the original too.</remarks>
    public static WadAnimation Clone(WadAnimation animation)
    {
        var copy = animation.Clone();

        foreach (var change in copy.StateChanges)
        {
            for (int i = 0; i < change.Dispatches.Count; i++)
            {
                var dispatch = change.Dispatches[i];

                change.Dispatches[i] = new WadAnimDispatch
                {
                    InFrame = dispatch.InFrame,
                    OutFrame = dispatch.OutFrame,
                    NextAnimation = dispatch.NextAnimation,
                    NextLowFrame = dispatch.NextLowFrame,
                    NextHighFrame = dispatch.NextHighFrame,
                    BlendFrames = dispatch.BlendFrames,
                    BlendCurve = dispatch.BlendCurve.Clone()
                };
            }
        }

        return copy;
    }

    /// <summary>Makes an animation of one key frame in the rest pose, as the Add button of the animation editor does.</summary>
    /// <param name="moveable">The moveable, whose bones give the number of the rotations.</param>
    /// <param name="name">The name.</param>
    /// <returns>The animation.</returns>
    public static WadAnimation CreateRestPose(WadMoveable moveable, string name)
    {
        var animation = new WadAnimation { FrameRate = 1, Name = name };
        var keyFrame = new WadKeyFrame();

        foreach (var _ in moveable.Bones)
            keyFrame.Angles.Add(new WadKeyFrameRotation());

        animation.KeyFrames.Add(keyFrame);

        return animation;
    }

    /// <summary>Makes a copy of a moveable with one more animation at the end of its list.</summary>
    /// <param name="moveable">The moveable.</param>
    /// <param name="animation">The animation, which the copy owns.</param>
    /// <returns>The copy.</returns>
    /// <exception cref="ArgumentException">The animation has key frames with another number of rotations than the moveable has bones.</exception>
    public static WadMoveable WithAdded(WadMoveable moveable, WadAnimation animation)
    {
        if (animation.KeyFrames.Any(frame => frame.Angles.Count != moveable.Bones.Count))
            throw new ArgumentException("The animation has key frames for another number of bones than the moveable has (" + moveable.Bones.Count + "); copy an animation of a moveable with the same skeleton.");

        var copy = WadObjectEdits.CopyMoveable(moveable);
        copy.Animations.Add(animation);

        return copy;
    }

    /// <summary>Makes a copy of a moveable without one animation; the next animations and the state changes that point past it move down, as the animation editor does.</summary>
    /// <param name="moveable">The moveable.</param>
    /// <param name="index">The index of the animation.</param>
    /// <param name="orphaned">The indices, after the deletion, of the animations that pointed at the deleted animation.</param>
    /// <returns>The copy.</returns>
    public static WadMoveable WithDeleted(WadMoveable moveable, int index, out IReadOnlyList<int> orphaned)
    {
        RequireIndex(moveable, index);

        var copy = WadObjectEdits.CopyMoveable(moveable);
        var pointing = new List<int>();

        copy.Animations.RemoveAt(index);

        for (int i = 0; i < copy.Animations.Count; i++)
        {
            var animation = copy.Animations[i];
            bool points = animation.NextAnimation == index || animation.StateChanges.Any(change => change.Dispatches.Any(dispatch => dispatch.NextAnimation == index));
            bool pointsPast = animation.NextAnimation > index || animation.StateChanges.Any(change => change.Dispatches.Any(dispatch => dispatch.NextAnimation > index));

            if (points)
                pointing.Add(i);

            if (!pointsPast)
                continue;

            // The animation changes: the copy gets a new instance with dispatches of its own, and the old one stays in the old moveable.
            var changed = Clone(animation);

            if (changed.NextAnimation > index)
                changed.NextAnimation--;

            foreach (var dispatch in changed.StateChanges.SelectMany(static change => change.Dispatches))
            {
                if (dispatch.NextAnimation > index)
                    dispatch.NextAnimation--;
            }

            copy.Animations[i] = changed;
        }

        orphaned = pointing;

        return copy;
    }

    /// <summary>Makes a copy of a moveable with other parameters of one animation.</summary>
    /// <param name="moveable">The moveable.</param>
    /// <param name="index">The index of the animation.</param>
    /// <param name="changes">The changes.</param>
    /// <returns>The copy, or <see langword="null"/> when nothing would change.</returns>
    /// <exception cref="ArgumentException">The index or a value is out of its range, or the name is empty.</exception>
    public static WadMoveable? WithProperties(WadMoveable moveable, int index, AnimationChanges changes)
    {
        RequireIndex(moveable, index);
        Validate(moveable, changes);

        var original = moveable.Animations[index];
        var animation = Clone(original);

        if (changes.Name is { } name)
            animation.Name = name.Trim();

        if (changes.FrameRate is { } rate && rate != animation.FrameRate)
        {
            // The animation editor keeps the length in game time: the end frame scales with the rate, unless the caller gives it.
            if (changes.EndFrame is null)
                animation.EndFrame = (ushort)Math.Clamp(Math.Round(animation.EndFrame / (animation.FrameRate / (double)rate)), 0.0, MaxEndFrame);

            animation.FrameRate = (byte)rate;
        }

        if (changes.EndFrame is { } endFrame)
            animation.EndFrame = (ushort)endFrame;

        if (changes.StateId is { } state)
            animation.StateId = (ushort)state;

        if (changes.NextAnimation is { } next)
            animation.NextAnimation = (ushort)next;

        if (changes.NextFrame is { } nextFrame)
            animation.NextFrame = (ushort)nextFrame;

        animation.StartVelocity = changes.StartVelocity ?? animation.StartVelocity;
        animation.EndVelocity = changes.EndVelocity ?? animation.EndVelocity;
        animation.StartLateralVelocity = changes.StartLateralVelocity ?? animation.StartLateralVelocity;
        animation.EndLateralVelocity = changes.EndLateralVelocity ?? animation.EndLateralVelocity;

        if (changes.BlendFrameCount is { } blend)
            animation.BlendFrameCount = (ushort)blend;

        if (SameParameters(original, animation))
            return null;

        var copy = WadObjectEdits.CopyMoveable(moveable);
        copy.Animations[index] = animation;

        return copy;
    }

    private static void Validate(WadMoveable moveable, AnimationChanges changes)
    {
        if (changes.Name is { } name && string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("The name of an animation must not be empty.");

        RequireRange(changes.FrameRate, 1, byte.MaxValue, "frame rate");
        RequireRange(changes.EndFrame, 0, MaxEndFrame, "end frame");
        RequireRange(changes.StateId, 0, ushort.MaxValue, "state id");
        RequireRange(changes.NextFrame, 0, ushort.MaxValue, "next frame");
        RequireRange(changes.BlendFrameCount, 0, ushort.MaxValue, "number of blend frames");

        if (changes.NextAnimation is { } next && (next < 0 || next >= moveable.Animations.Count))
            throw new ArgumentException("The next animation is the index of an animation of the moveable, from 0 to " + (moveable.Animations.Count - 1) + ", not " + next + ".");

        foreach (var velocity in new[] { changes.StartVelocity, changes.EndVelocity, changes.StartLateralVelocity, changes.EndLateralVelocity })
        {
            if (velocity is { } value && !float.IsFinite(value))
                throw new ArgumentException("A velocity must be a finite number.");
        }
    }

    private static void RequireRange(int? value, int minimum, int maximum, string what)
    {
        if (value is { } number && (number < minimum || number > maximum))
            throw new ArgumentException("The " + what + " is from " + minimum + " to " + maximum + ", not " + number + ".");
    }

    private static bool SameParameters(WadAnimation first, WadAnimation second)
        => first.Name == second.Name
            && first.FrameRate == second.FrameRate
            && first.EndFrame == second.EndFrame
            && first.StateId == second.StateId
            && first.NextAnimation == second.NextAnimation
            && first.NextFrame == second.NextFrame
            && first.StartVelocity.Equals(second.StartVelocity)
            && first.EndVelocity.Equals(second.EndVelocity)
            && first.StartLateralVelocity.Equals(second.StartLateralVelocity)
            && first.EndLateralVelocity.Equals(second.EndLateralVelocity)
            && first.BlendFrameCount == second.BlendFrameCount;
}
