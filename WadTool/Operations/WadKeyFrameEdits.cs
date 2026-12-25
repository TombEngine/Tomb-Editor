#nullable enable

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Numerics;
using System.Text;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.Analysis.WadValidation;
using TombLib.Wad;
using TombLib.Wad.AnimationEditing;

namespace WadTool.Operations;

/// <summary>Other values of one key frame; a <see langword="null"/> member and a bone that is not named keep their values.</summary>
/// <param name="Offset">The position of the root, in world units.</param>
/// <param name="Box">The bounding box, in world units.</param>
/// <param name="Rotations">The rotations of the bones, in degrees.</param>
internal sealed record KeyFrameChange(Vector3? Offset, BoundingBox? Box, IReadOnlyList<(int Bone, Vector3 Degrees)> Rotations);

/// <summary>
/// Edits the key frames of the animations of a moveable without the animation editor, with the same edits (<see cref="KeyFrameEdits"/>). Every edit makes a new instance of the moveable
/// (see <see cref="WadObjectEdits"/>), and what names a game frame of the animation follows: its commands, the ranges of its state changes and the links of the other animations.
/// </summary>
internal static class WadKeyFrameEdits
{
    /// <summary>The largest coordinate of an offset and of a box, which the level formats store in 16 bits.</summary>
    public const float MaxCoordinate = short.MaxValue;

    /// <summary>Computes the fingerprint of the key frames of an animation: their values and the frame rate.</summary>
    /// <param name="animation">The animation.</param>
    /// <returns>Sixteen hexadecimal digits.</returns>
    public static string Fingerprint(WadAnimation animation)
        => WadObjectEdits.Fingerprint(DescribeKeyFrames(animation));

    /// <summary>Checks an animation and the fingerprint of its key frames that a command was given.</summary>
    /// <param name="moveable">The moveable.</param>
    /// <param name="index">The index of the animation.</param>
    /// <param name="fingerprint">The fingerprint, or <see langword="null"/> when the command was given none.</param>
    /// <returns>The animation.</returns>
    /// <exception cref="ArgumentException">The moveable has no animation with the index.</exception>
    /// <exception cref="InvalidOperationException">The key frames changed since the fingerprint was taken.</exception>
    public static WadAnimation Require(WadMoveable moveable, int index, string? fingerprint)
    {
        WadAnimationEdits.RequireIndex(moveable, index);

        var animation = moveable.Animations[index];

        if (fingerprint is not null && !string.Equals(fingerprint, Fingerprint(animation), StringComparison.Ordinal))
            throw new InvalidOperationException("The key frames of animation " + index + " of the moveable " + moveable.Id.TypeId + " changed since they were read: read them again with animation.getFrames.");

        return animation;
    }

    /// <summary>Checks that every key frame of an animation rotates the bones of the moveable, which an edit that reads the rotations needs.</summary>
    /// <param name="moveable">The moveable.</param>
    /// <param name="animation">The animation.</param>
    /// <exception cref="ArgumentException">A key frame has another number of rotations.</exception>
    public static void RequireSkeleton(WadMoveable moveable, WadAnimation animation)
    {
        int mismatch = animation.KeyFrames.FindIndex(keyFrame => keyFrame.Angles.Count != moveable.Bones.Count);

        if (mismatch >= 0)
        {
            throw new ArgumentException("Key frame " + mismatch + " of the animation \"" + animation.Name + "\" rotates " + animation.KeyFrames[mismatch].Angles.Count
                + " bones, and the moveable " + moveable.Id.TypeId + " has " + moveable.Bones.Count + ": the animation was made for another skeleton.");
        }
    }

    /// <summary>Checks a range of key frames.</summary>
    /// <param name="animation">The animation.</param>
    /// <param name="first">The first key frame, or <see langword="null"/> for the first one of the animation.</param>
    /// <param name="last">The last key frame, or <see langword="null"/> for the last one of the animation.</param>
    /// <returns>The range.</returns>
    /// <exception cref="ArgumentException">The animation has no key frames, or not the ones of the range.</exception>
    public static (int First, int Last) RequireRange(WadAnimation animation, int? first, int? last)
    {
        int count = animation.KeyFrames.Count;

        if (count == 0)
            throw new ArgumentException("The animation \"" + animation.Name + "\" has no key frames.");

        var range = (First: first ?? 0, Last: last ?? count - 1);

        if (range.First < 0 || range.Last >= count || range.First > range.Last)
            throw new ArgumentException("The key frames of the animation are 0 to " + (count - 1) + ", so there is no range from " + range.First + " to " + range.Last + ".");

        return range;
    }

    /// <summary>Checks that an animation stays in the length that the animation editor and the level formats take, before an edit makes its key frames.</summary>
    /// <param name="keyFrameCount">The number of key frames after the edit.</param>
    /// <param name="frameRate">The game frames per key frame.</param>
    /// <exception cref="ArgumentException">The animation would be too long.</exception>
    public static void RequireLength(long keyFrameCount, int frameRate)
    {
        long last = (keyFrameCount - 1) * Math.Max(frameRate, 1);

        if (last > WadAnimationEdits.MaxEndFrame)
            throw new ArgumentException("The animation would end at game frame " + last + "; the last one that an animation can have is " + WadAnimationEdits.MaxEndFrame + ".");
    }

    /// <summary>Makes a copy of a moveable with an edit of the key frames of one animation, and with everything that names a game frame of the animation moved along.</summary>
    /// <param name="moveable">The moveable.</param>
    /// <param name="index">The index of the animation.</param>
    /// <param name="edit">The edit, which changes the key frames of its argument and tells where the game frames went, or <see langword="null"/> when they stayed.</param>
    /// <param name="warnings">Gets what may need a fix.</param>
    /// <returns>The copy, or <see langword="null"/> when nothing would change.</returns>
    public static WadMoveable? With(WadMoveable moveable, int index, Func<WadAnimation, GameFrameMap?> edit, ICollection<string> warnings)
    {
        var original = moveable.Animations[index];
        var animation = CopyWithSameKeyFrames(original);
        var copy = WadObjectEdits.CopyMoveable(moveable);

        copy.Animations[index] = animation;

        var map = edit(animation);
        bool linksMoved = false;

        if (map is not null)
        {
            AnimationFrameLinks.MoveCommands(animation, map);

            if (AnimationFrameLinks.MoveRanges(animation, map) is var emptied and > 0)
                warnings.Add(emptied + " state changes had only frames that are gone, and keep the one frame that took their place: check them with animation.get.");

            linksMoved = MoveLinks(copy, index, map);
        }

        return !linksMoved && Describe(original) == Describe(animation) ? null : copy;
    }

    /// <summary>Makes a key frame with other values.</summary>
    /// <param name="keyFrame">The key frame, which stays as it is.</param>
    /// <param name="change">The other values.</param>
    /// <returns>The new key frame, or <paramref name="keyFrame"/> itself when every value is the one that it has.</returns>
    /// <exception cref="ArgumentException">A bone does not exist or is named twice, or a value is not a number that the wad can store.</exception>
    public static WadKeyFrame Apply(WadKeyFrame keyFrame, KeyFrameChange change)
    {
        var changed = keyFrame.Clone();

        if (change.Offset is { } offset && offset != keyFrame.Offset)
        {
            RequireCoordinates(offset, "offset");
            changed.Offset = offset;
        }

        if (change.Box is { } box && box != keyFrame.BoundingBox)
        {
            RequireBox(box);
            changed.BoundingBox = box;
        }

        foreach (var (bone, degrees) in change.Rotations)
        {
            if (bone < 0 || bone >= changed.Angles.Count)
                throw new ArgumentException("The bones are 0 to " + (changed.Angles.Count - 1) + ", so there is no bone " + bone + "; object.get lists them.");

            if (!IsFinite(degrees))
                throw new ArgumentException("The angles of bone " + bone + " must be finite numbers.");

            changed.Angles[bone] = new WadKeyFrameRotation { Rotations = degrees };
        }

        if (change.Rotations.GroupBy(static rotation => rotation.Bone).FirstOrDefault(static bones => bones.Skip(1).Any()) is { } twice)
            throw new ArgumentException("Bone " + twice.Key + " is named twice in one key frame.");

        return changed.Offset == keyFrame.Offset && changed.BoundingBox == keyFrame.BoundingBox && SameAngles(changed, keyFrame) ? keyFrame : changed;
    }

    /// <summary>Checks a bounding box of a key frame.</summary>
    /// <param name="box">The box, whose minimum holds the top as the animation editor makes it.</param>
    /// <exception cref="ArgumentException">A side is not a number that the wad can store, or two opposite sides are swapped.</exception>
    public static void RequireBox(BoundingBox box)
    {
        RequireCoordinates(box.Minimum, "bounding box");
        RequireCoordinates(box.Maximum, "bounding box");

        if (box.Minimum.X > box.Maximum.X || box.Minimum.Z > box.Maximum.Z)
            throw new ArgumentException("The bounding box is inverted: minX must not be above maxX, and minZ not above maxZ.");

        if (box.Minimum.Y < box.Maximum.Y)
            throw new ArgumentException("The bounding box is inverted: top must not be below bottom (a larger number is higher).");
    }

    /// <summary>Makes a copy of a moveable with one animation split in two at a key frame, which both parts have. The second part goes to the end of the list.</summary>
    /// <param name="moveable">The moveable.</param>
    /// <param name="index">The index of the animation, which becomes the first part.</param>
    /// <param name="keyFrame">The key frame.</param>
    /// <param name="name">The name of the second part, or <see langword="null"/> for the one that the animation editor gives.</param>
    /// <param name="link">Whether the first part leads to the second one, so the two play as the animation did.</param>
    /// <returns>The copy.</returns>
    /// <exception cref="ArgumentException">The animation has too few key frames, or the key frame is its first or last one.</exception>
    public static WadMoveable WithSplit(WadMoveable moveable, int index, int keyFrame, string? name, bool link)
    {
        var original = moveable.Animations[index];
        int count = original.KeyFrames.Count;

        if (count < AnimationSplit.MinKeyFrames)
            throw new ArgumentException("An animation needs " + AnimationSplit.MinKeyFrames + " key frames to be split; this one has " + count + ".");

        if (keyFrame < 1 || keyFrame > count - 2)
            throw new ArgumentException("The key frame of the split is from 1 to " + (count - 2) + ", because each part needs two key frames, not " + keyFrame + ".");

        if (name is not null && string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("The name of an animation must not be empty.");

        var first = CopyWithSameKeyFrames(original);
        var second = CopyWithSameKeyFrames(original);
        var copy = WadObjectEdits.CopyMoveable(moveable);
        int secondIndex = copy.Animations.Count;
        int cut = AnimationSplit.GetCut(original, keyFrame);

        second.Name = name?.Trim() ?? original.Name + AnimationSplit.SecondNameSuffix;
        AnimationSplit.Divide(first, keyFrame, second);
        copy.Animations[index] = first;
        copy.Animations.Add(second);

        _ = MoveLinks(copy, index, other => AnimationSplit.MoveLinks(other, index, secondIndex, cut));

        if (link)
            AnimationSplit.Link(copy.Animations[index], secondIndex);

        return copy;
    }

    /// <summary>Makes a copy of a moveable with broken links and frame ranges of its animations repaired, as the Animation Fixer does.</summary>
    /// <param name="moveable">The moveable.</param>
    /// <param name="indices">The indices of the animations to repair.</param>
    /// <param name="fixes">What to repair.</param>
    /// <param name="gameVersion">The game version of the wad.</param>
    /// <param name="changed">The indices of the animations that changed.</param>
    /// <returns>The copy, or <see langword="null"/> when nothing was broken.</returns>
    public static WadMoveable? WithFixes(WadMoveable moveable, IReadOnlyList<int> indices, IReadOnlyCollection<WadAnimationFix> fixes, TRVersion.Game gameVersion, out IReadOnlyList<int> changed)
    {
        var copy = WadObjectEdits.CopyMoveable(moveable);

        foreach (int index in indices)
            copy.Animations[index] = CopyWithSameKeyFrames(copy.Animations[index]);

        changed = WadAnimationFixer.Fix(copy.Animations, indices, fixes, gameVersion, moveable.Id.TypeId);

        return changed.Count == 0 ? null : copy;
    }

    /// <summary>Copies an animation with its commands and dispatches, and with the key frames themselves, which no edit changes.</summary>
    /// <param name="animation">The animation.</param>
    /// <returns>The copy.</returns>
    public static WadAnimation CopyWithSameKeyFrames(WadAnimation animation)
    {
        var copy = animation.Clone();

        copy.KeyFrames.Clear();
        copy.KeyFrames.AddRange(animation.KeyFrames);

        return copy;
    }

    /// <summary>Moves the links to the frames of an animation that was edited.</summary>
    /// <param name="copy">The copy of the moveable, which gets copies of the animations whose links move.</param>
    /// <param name="index">The index of the edited animation.</param>
    /// <param name="map">Where its game frames went.</param>
    /// <returns><see langword="true"/> when a link moved.</returns>
    public static bool MoveLinks(WadMoveable copy, int index, GameFrameMap map)
        => MoveLinks(copy, index, other => AnimationFrameLinks.MoveLinks(other, index, map));

    // Moves the links of the animations that lead to one animation. An animation that changes is a copy of the one in the wad: the old one stays in the old moveable.
    private static bool MoveLinks(WadMoveable copy, int target, Func<WadAnimation, bool> move)
    {
        bool moved = false;

        for (int i = 0; i < copy.Animations.Count; i++)
        {
            if (!AnimationFrameLinks.LeadsTo(copy.Animations[i], target))
                continue;

            var other = CopyWithSameKeyFrames(copy.Animations[i]);

            if (!move(other))
                continue;

            copy.Animations[i] = other;
            moved = true;
        }

        return moved;
    }

    private static void RequireCoordinates(Vector3 value, string what)
    {
        if (!IsFinite(value) || Vector3.Abs(value) is var size && MathF.Max(size.X, MathF.Max(size.Y, size.Z)) > MaxCoordinate)
            throw new ArgumentException("The coordinates of the " + what + " are from -" + MaxCoordinate + " to " + MaxCoordinate + " world units.");
    }

    private static bool IsFinite(Vector3 value)
        => float.IsFinite(value.X) && float.IsFinite(value.Y) && float.IsFinite(value.Z);

    private static bool SameAngles(WadKeyFrame first, WadKeyFrame second)
        => first.Angles.Select(static angle => angle.Rotations).SequenceEqual(second.Angles.Select(static angle => angle.Rotations));

    // Everything that an edit of the key frames can change, as text.
    private static string Describe(WadAnimation animation)
    {
        var text = new StringBuilder(DescribeKeyFrames(animation));

        _ = text.Append(animation.EndFrame).Append(';');

        foreach (var command in animation.AnimCommands)
            _ = text.Append(command.Parameter1).Append(';');

        foreach (var dispatch in animation.StateChanges.SelectMany(static change => change.Dispatches))
            _ = text.Append(dispatch.InFrame).Append(',').Append(dispatch.OutFrame).Append(';');

        return text.ToString();
    }

    private static string DescribeKeyFrames(WadAnimation animation)
    {
        var text = new StringBuilder();

        _ = text.Append(animation.FrameRate).Append(';').Append(animation.KeyFrames.Count).Append(';');

        foreach (var keyFrame in animation.KeyFrames)
        {
            Append(keyFrame.Offset);
            Append(keyFrame.BoundingBox.Minimum);
            Append(keyFrame.BoundingBox.Maximum);

            foreach (var angle in keyFrame.Angles)
                Append(angle.Rotations);

            _ = text.Append(';');
        }

        return text.ToString();

        void Append(Vector3 value)
            => text.Append(CultureInfo.InvariantCulture, $"{value.X},{value.Y},{value.Z}|");
    }
}
