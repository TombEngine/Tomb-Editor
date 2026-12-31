#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace TombLib.Wad.AnimationEditing;

/// <summary>
/// The edits of the key frames of an animation that the animation editor and the animation commands share: insert and delete key frames, blend between two of them, change the number of key
/// frames for the same movement, turn a range around and mirror it.
/// </summary>
/// <remarks>
/// <para>
/// An edit changes the list of the key frames, and the end frame and the frame rate of the animation with it. It never changes a key frame: a key frame with other values is a new instance, and
/// every key frame that the edit leaves alone keeps its instance and its exact values. The animation commands, the state changes and the links of other animations stay as they are; the returned
/// map tells where every game frame went, and <see cref="AnimationFrameLinks"/> makes them follow.
/// </para>
/// <para>
/// The caller checks the indices and the counts. An animation that played to its end (<see cref="PlaysToEnd"/>) still does after an edit, and one that ended earlier ends at the same pose.
/// </para>
/// </remarks>
public static class KeyFrameEdits
{
    /// <summary>Makes a key frame in the rest pose of a skeleton: no offset, no turn and no bounding box.</summary>
    /// <param name="boneCount">The number of bones.</param>
    /// <returns>The key frame.</returns>
    public static WadKeyFrame CreateRestPose(int boneCount)
        => Create(Vector3.Zero, new BoundingBox(), Enumerable.Repeat(new WadKeyFrameRotation(), boneCount));

    /// <summary>Makes a key frame.</summary>
    /// <param name="offset">The position of the root.</param>
    /// <param name="box">The bounding box.</param>
    /// <param name="rotations">The rotations of the bones, in their order.</param>
    /// <returns>The key frame.</returns>
    public static WadKeyFrame Create(Vector3 offset, BoundingBox box, IEnumerable<WadKeyFrameRotation> rotations)
    {
        var keyFrame = new WadKeyFrame { Offset = offset, BoundingBox = box };

        keyFrame.Angles.AddRange(rotations);

        return keyFrame;
    }

    /// <summary>
    /// Gets a value indicating whether an animation plays its key frames to the end. One that stops a game frame before its last key frame does too: many do, so that a loop does not show the
    /// same pose twice.
    /// </summary>
    /// <param name="animation">The animation.</param>
    /// <returns><see langword="false"/> when the animation ends earlier.</returns>
    public static bool PlaysToEnd(WadAnimation animation)
        => GameFrameMap.PlaysToEnd(animation.EndFrame, GameFrameMap.LastFrame(animation.KeyFrames.Count, animation.FrameRate), animation.FrameRate);

    /// <summary>Inserts key frames.</summary>
    /// <param name="animation">The animation.</param>
    /// <param name="index">The index that the first new key frame gets, up to the number of key frames.</param>
    /// <param name="keyFrames">The key frames, which the animation owns after the edit.</param>
    /// <returns>Where the game frames went.</returns>
    public static GameFrameMap Insert(WadAnimation animation, int index, IReadOnlyCollection<WadKeyFrame> keyFrames)
    {
        double[] places = [.. Enumerable.Range(0, animation.KeyFrames.Count).Select(keyFrame => keyFrame < index ? keyFrame : (double)keyFrame + keyFrames.Count)];

        animation.KeyFrames.InsertRange(index, keyFrames);

        return Finish(animation, places, animation.FrameRate);
    }

    /// <summary>Deletes a range of key frames.</summary>
    /// <param name="animation">The animation.</param>
    /// <param name="first">The first key frame of the range.</param>
    /// <param name="last">The last key frame of the range.</param>
    /// <returns>Where the game frames went.</returns>
    public static GameFrameMap Delete(WadAnimation animation, int first, int last)
    {
        int deleted = last - first + 1;

        // A frame of the range goes to the key frame that takes its place, and the end of something to the key frame before the range. Without one, that is a place before the start, by which the map sees that nothing is left.
        double[] places = Places(first);
        double[] lastPlaces = Places(first - 1);

        animation.KeyFrames.RemoveRange(first, deleted);

        return Finish(animation, places, animation.FrameRate, lastPlaces);

        double[] Places(int deletedPlace)
            => [.. Enumerable.Range(0, animation.KeyFrames.Count).Select(keyFrame => keyFrame < first ? keyFrame : keyFrame > last ? keyFrame - deleted : (double)deletedPlace)];
    }

    /// <summary>Replaces a range of key frames with others. The game frames of the range spread evenly over the new key frames.</summary>
    /// <param name="animation">The animation.</param>
    /// <param name="first">The first key frame of the range.</param>
    /// <param name="last">The last key frame of the range.</param>
    /// <param name="keyFrames">The key frames, at least one, which the animation owns after the edit.</param>
    /// <returns>Where the game frames went.</returns>
    public static GameFrameMap Replace(WadAnimation animation, int first, int last, IReadOnlyCollection<WadKeyFrame> keyFrames)
    {
        int replaced = last - first + 1;

        double[] places = [.. Enumerable.Range(0, animation.KeyFrames.Count).Select(keyFrame =>
            keyFrame < first ? keyFrame
            : keyFrame > last ? (double)keyFrame - replaced + keyFrames.Count
            : first + ((keyFrame - first) * (double)keyFrames.Count / replaced))];

        animation.KeyFrames.RemoveRange(first, replaced);
        animation.KeyFrames.InsertRange(first, keyFrames);

        return Finish(animation, places, animation.FrameRate);
    }

    /// <summary>Deletes the last key frame and every <paramref name="step"/>th key frame before it. The frame rate stays, so the animation plays faster.</summary>
    /// <param name="animation">The animation.</param>
    /// <param name="step">The distance between two deleted key frames, greater than one.</param>
    /// <returns>Where the game frames went.</returns>
    public static GameFrameMap DeleteEveryNth(WadAnimation animation, int step)
    {
        int count = animation.KeyFrames.Count;
        double[] places = new double[count];
        List<WadKeyFrame> kept = [];

        for (int i = 0; i < count; i++)
        {
            bool isDeleted = (count - 1 - i) % step == 0;

            // A deleted key frame lies between its neighbours, which are both kept because the step is greater than one.
            places[i] = isDeleted ? Math.Max(kept.Count - 0.5, 0.0) : kept.Count;

            if (!isDeleted)
                kept.Add(animation.KeyFrames[i]);
        }

        animation.KeyFrames.Clear();
        animation.KeyFrames.AddRange(kept);

        return Finish(animation, places, animation.FrameRate);
    }

    /// <summary>
    /// Replaces the key frames between two key frames with <paramref name="count"/> key frames that blend from the first to the second: the root position and the bounding box move in a
    /// straight line and every bone turns along the shortest arc. A second key frame before the first closes a loop: the first must be the last key frame of the animation, and the new key
    /// frames follow it.
    /// </summary>
    /// <param name="animation">The animation.</param>
    /// <param name="first">The index of the key frame that the blend starts from.</param>
    /// <param name="last">The index of the key frame that the blend ends at; the key frames between the two are removed.</param>
    /// <param name="count">The number of key frames to insert after <paramref name="first"/>.</param>
    /// <returns>Where the game frames went.</returns>
    public static GameFrameMap Interpolate(WadAnimation animation, int first, int last, int count)
    {
        var keyFrames = animation.KeyFrames;
        var from = keyFrames[first];
        var to = keyFrames[last];
        int removed = Math.Max(last - first - 1, 0);

        // The game frames between the two key frames spread evenly over the new ones.
        double[] places = [.. Enumerable.Range(0, keyFrames.Count).Select(keyFrame =>
            keyFrame <= first ? keyFrame
            : keyFrame >= last ? (double)keyFrame - removed + count
            : first + ((keyFrame - first) * (count + 1.0) / (last - first)))];

        keyFrames.RemoveRange(first + 1, removed);
        keyFrames.InsertRange(first + 1, Enumerable.Range(1, count).Select(step => Blend(from, to, step / (count + 1.0f))));

        return Finish(animation, places, animation.FrameRate);
    }

    /// <summary>Slows an animation down: puts <paramref name="multiplier"/> - 1 blended key frames between every two key frames. The frame rate stays, so it plays longer.</summary>
    /// <param name="animation">The animation.</param>
    /// <param name="multiplier">The factor of the length, greater than one.</param>
    /// <returns>Where the game frames went.</returns>
    public static GameFrameMap Resample(WadAnimation animation, int multiplier)
        => Resample(animation, multiplier, animation.FrameRate);

    /// <summary>Gives an animation a key frame for every game frame: the frame rate becomes one, and every pose stays on its game frame.</summary>
    /// <param name="animation">The animation.</param>
    /// <returns>Where the game frames went: each stays.</returns>
    public static GameFrameMap ResampleToGameFrames(WadAnimation animation)
        => Resample(animation, Math.Max((int)animation.FrameRate, 1), 1);

    /// <summary>Turns a range of key frames around.</summary>
    /// <param name="animation">The animation.</param>
    /// <param name="first">The first key frame of the range.</param>
    /// <param name="last">The last key frame of the range.</param>
    /// <returns>Where the game frames went.</returns>
    public static GameFrameMap Reverse(WadAnimation animation, int first, int last)
    {
        animation.KeyFrames.Reverse(first, last - first + 1);

        return GameFrameMap.FromReversal(animation.KeyFrames.Count, animation.FrameRate, first, last);
    }

    /// <summary>
    /// Gets a value indicating whether the root of most key frames is turned a quarter turn off the identity, so that a mirror of the animation pairs the bones across the depth axis instead of
    /// the width axis.
    /// </summary>
    /// <param name="keyFrames">The key frames of the animation; there is at least one.</param>
    /// <returns>Whether the mirror flips the depth axis.</returns>
    public static bool MirrorFlipsDepth(IReadOnlyCollection<WadKeyFrame> keyFrames)
    {
        int turned = keyFrames.Count(static keyFrame => Math.Round(keyFrame.Angles[0].Rotations.Y / 90.0f) * 90.0f % 180.0f != 0.0f);

        return turned > keyFrames.Count * 0.5f;
    }

    /// <summary>
    /// Mirrors a range of key frames across the width axis: the root position and the bounding box flip their width, the bones of each pair swap their rotations and every rotation turns the
    /// other way.
    /// </summary>
    /// <param name="animation">The animation.</param>
    /// <param name="bonePairs">The pairs of mirrored bones; a bone without a partner has <c>-1</c> as its second index.</param>
    /// <param name="first">The first key frame of the range.</param>
    /// <param name="last">The last key frame of the range.</param>
    public static void Mirror(WadAnimation animation, IReadOnlyList<int[]> bonePairs, int first, int last)
    {
        for (int i = first; i <= last; i++)
            animation.KeyFrames[i] = Mirror(animation.KeyFrames[i], bonePairs);
    }

    private static WadKeyFrame Mirror(WadKeyFrame keyFrame, IReadOnlyList<int[]> bonePairs)
    {
        WadKeyFrameRotation[] rotations = [.. keyFrame.Angles];

        foreach (var pair in bonePairs)
        {
            int partner = pair[1] == -1 ? pair[0] : pair[1];

            rotations[pair[0]] = Mirror(keyFrame.Angles[partner]);
            rotations[partner] = Mirror(keyFrame.Angles[pair[0]]);
        }

        var box = keyFrame.BoundingBox;

        // The left side of the box becomes its right side, so the box keeps its smaller width at the minimum.
        return Create(
            keyFrame.Offset with { X = 0.0f - keyFrame.Offset.X },
            new BoundingBox(box.Minimum with { X = 0.0f - box.Maximum.X }, box.Maximum with { X = 0.0f - box.Minimum.X }),
            rotations);
    }

    private static WadKeyFrameRotation Mirror(WadKeyFrameRotation rotation)
        => new() { Rotations = new Vector3(rotation.Rotations.X, 360.0f - rotation.Rotations.Y, 360.0f - rotation.Rotations.Z) };

    private static GameFrameMap Resample(WadAnimation animation, int multiplier, int newFrameRate)
    {
        var keyFrames = animation.KeyFrames;
        double[] places = [.. Enumerable.Range(0, keyFrames.Count).Select(keyFrame => (double)keyFrame * multiplier)];
        List<WadKeyFrame> resampled = [];

        for (int i = 0; i < keyFrames.Count; i++)
        {
            resampled.Add(keyFrames[i]);

            if (i + 1 < keyFrames.Count)
                resampled.AddRange(Enumerable.Range(1, multiplier - 1).Select(step => Blend(keyFrames[i], keyFrames[i + 1], step / (float)multiplier)));
        }

        keyFrames.Clear();
        keyFrames.AddRange(resampled);

        return Finish(animation, places, newFrameRate);
    }

    // The editor turns the angles into a quaternion this way, and MathC.QuaternionToEuler back.
    private static WadKeyFrame Blend(WadKeyFrame from, WadKeyFrame to, float amount)
    {
        return Create(
            Vector3.Lerp(from.Offset, to.Offset, amount),
            new BoundingBox(
                Vector3.Lerp(from.BoundingBox.Minimum, to.BoundingBox.Minimum, amount),
                Vector3.Lerp(from.BoundingBox.Maximum, to.BoundingBox.Maximum, amount)),
            from.Angles.Zip(to.Angles, (start, end) => Blend(start, end, amount)));
    }

    private static WadKeyFrameRotation Blend(WadKeyFrameRotation from, WadKeyFrameRotation to, float amount)
    {
        // A bone that does not turn keeps its exact angles.
        if (from.Rotations == to.Rotations)
            return from;

        var turned = Quaternion.Slerp(ToQuaternion(from), ToQuaternion(to), amount);

        return new WadKeyFrameRotation { Rotations = MathC.SignedRadToDeg(MathC.QuaternionToEuler(turned)) };
    }

    private static Quaternion ToQuaternion(WadKeyFrameRotation rotation)
    {
        var angles = rotation.RotationVectorInRadians;

        return Quaternion.CreateFromYawPitchRoll(angles.Y, angles.X, angles.Z);
    }

    // The key frames are the new ones already: the map tells the end frame where to go.
    private static GameFrameMap Finish(WadAnimation animation, double[] places, int newFrameRate, double[]? lastPlaces = null)
    {
        var map = GameFrameMap.FromPlaces(places, animation.FrameRate, newFrameRate, animation.KeyFrames.Count, lastPlaces);

        animation.FrameRate = (byte)newFrameRate;
        animation.EndFrame = (ushort)Math.Clamp(map.MoveEnd(animation.EndFrame), 0, ushort.MaxValue);

        return map;
    }
}
