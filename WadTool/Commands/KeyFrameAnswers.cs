#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using TombLib;
using TombLib.Wad;
using WadTool.Operations;
using WadTool.Sessions;

namespace WadTool.Commands;

/// <summary>Turns the key frames of the wad into the answers of the animation commands, and their arguments into changes of key frames.</summary>
internal static class KeyFrameAnswers
{
    /// <summary>The key frames that one answer holds when the caller names no limit.</summary>
    public const int DefaultLimit = 10;

    /// <summary>The most key frames that one answer holds.</summary>
    public const int MaxLimit = 100;

    /// <summary>The most rotations of bones that one answer holds, over all of its key frames.</summary>
    public const int MaxRotations = 1000;

    /// <summary>The most warnings of a batch import that one answer holds.</summary>
    public const int MaxWarnings = 100;

    /// <summary>Describes a page of the key frames of an animation.</summary>
    /// <param name="area">The wad of the moveable, by name.</param>
    /// <param name="moveable">The moveable.</param>
    /// <param name="index">The index of the animation, which exists.</param>
    /// <param name="offset">The index of the first key frame.</param>
    /// <param name="limit">The most key frames.</param>
    /// <param name="bones">The bones whose rotations are answered, or <see langword="null"/> for all.</param>
    /// <returns>The answer.</returns>
    /// <exception cref="ArgumentException">The offset, the limit or a bone is out of its range.</exception>
    public static KeyFramePage Describe(WadArea area, WadMoveable moveable, int index, int offset, int limit, IReadOnlyList<int>? bones)
    {
        if (offset < 0)
            throw new ArgumentException("The offset must not be negative, not " + offset + ".");

        if (limit is < 1 or > MaxLimit)
            throw new ArgumentException("The limit is from 1 to " + MaxLimit + ", not " + limit + ".");

        RequireBones(bones, moveable.Bones.Count);

        var animation = moveable.Animations[index];
        int[]? chosen = bones is null ? null : [.. bones.Distinct()];
        List<KeyFrameValues> frames = [];
        int rotations = 0;

        for (int i = offset; i < animation.KeyFrames.Count && frames.Count < limit; i++)
        {
            var keyFrame = animation.KeyFrames[i];

            // A key frame of a broken wad can have fewer rotations than the moveable has bones.
            int[] shown = chosen is null ? [.. Enumerable.Range(0, keyFrame.Angles.Count)] : [.. chosen.Where(bone => bone < keyFrame.Angles.Count)];

            rotations += shown.Length;

            if (rotations > MaxRotations && frames.Count > 0)
                break;

            frames.Add(new KeyFrameValues(
                i,
                new KeyFrameOffset(keyFrame.Offset.X, keyFrame.Offset.Y, keyFrame.Offset.Z),
                FromBox(keyFrame.BoundingBox),
                [.. shown.Select(bone => DescribeRotation(bone, keyFrame.Angles[bone].Rotations))]));
        }

        return new KeyFramePage(
            WadAnswers.NameOf(area),
            WadObjectIdArgument.From(moveable.Id),
            index,
            animation.FrameRate,
            animation.KeyFrames.Count,
            offset,
            Math.Max(animation.KeyFrames.Count - offset - frames.Count, 0),
            WadAnimationEdits.Fingerprint(moveable),
            WadKeyFrameEdits.Fingerprint(animation),
            frames);
    }

    /// <summary>Checks the indices of bones.</summary>
    /// <param name="bones">The indices, or <see langword="null"/>.</param>
    /// <param name="count">The number of bones of the moveable.</param>
    /// <exception cref="ArgumentException">A bone does not exist.</exception>
    public static void RequireBones(IReadOnlyList<int>? bones, int count)
    {
        foreach (int bone in bones ?? [])
        {
            if (bone < 0 || bone >= count)
                throw new ArgumentException("The bones of the moveable are 0 to " + (count - 1) + ", so there is no bone " + bone + "; object.get lists them.");
        }
    }

    /// <summary>Reads the values of a key frame.</summary>
    /// <param name="values">The argument.</param>
    /// <returns>The change of a key frame.</returns>
    public static KeyFrameChange ToChange(KeyFrameValues values)
        => new(
            values.Offset is { } offset ? new Vector3(offset.X, offset.Y, offset.Z) : null,
            values.BoundingBox is { } box ? ToBox(box) : null,
            [.. (values.Rotations ?? []).Select(static rotation => WadAnswers.Required(rotation, "rotations")).Select(static rotation => (rotation.Bone, new Vector3(rotation.X, rotation.Y, rotation.Z)))]);

    /// <summary>Turns a box of the arguments into a box of a key frame, whose minimum holds the top.</summary>
    /// <param name="box">The box.</param>
    /// <returns>The box of the key frame.</returns>
    public static BoundingBox ToBox(KeyFrameBox box)
        => new(new Vector3(box.MinX, box.Top, box.MinZ), new Vector3(box.MaxX, box.Bottom, box.MaxZ));

    /// <summary>Gets the box around the boxes of key frames.</summary>
    /// <param name="boxes">The boxes.</param>
    /// <returns>The box, or <see langword="null"/> without boxes.</returns>
    public static KeyFrameBox? Enclose(IEnumerable<BoundingBox> boxes)
        => boxes.Select(FromBox).Aggregate((KeyFrameBox?)null, static (all, box) => all is null ? box : new KeyFrameBox(
            Math.Min(all.MinX, box.MinX),
            Math.Max(all.MaxX, box.MaxX),
            Math.Max(all.Top, box.Top),
            Math.Min(all.Bottom, box.Bottom),
            Math.Min(all.MinZ, box.MinZ),
            Math.Max(all.MaxZ, box.MaxZ)));

    private static KeyFrameBox FromBox(BoundingBox box)
        => new(box.Minimum.X, box.Maximum.X, box.Minimum.Y, box.Maximum.Y, box.Minimum.Z, box.Maximum.Z);

    private static BoneRotation DescribeRotation(int bone, Vector3 degrees)
        => new(bone, degrees.X, degrees.Y, degrees.Z);
}
