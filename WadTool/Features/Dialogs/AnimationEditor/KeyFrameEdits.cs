#nullable enable

using System;
using System.Collections.Generic;
using System.Numerics;
using TombLib;
using TombLib.Graphics;
using TombLib.Wad;

namespace WadTool.Features.Dialogs.AnimEditor;

/// <summary>
/// The edits of the animation editor on the keyframes of an animation: the frames blended between two keyframes, the reversed and the mirrored ranges, the thinned animation, and
/// the anim commands that follow a change of the frame count. The editor pushes the undo step and refreshes its view around them.
/// </summary>
public static class KeyFrameEdits
{
    /// <summary>
    /// Replaces the keyframes between two keyframes with <paramref name="count"/> keyframes that blend from the first to the second: the root position and the bounding box move
    /// in a straight line and every bone turns along the shortest arc.
    /// </summary>
    /// <param name="keyFrames">The keyframes of the animation.</param>
    /// <param name="bones">The bones of the moveable, which give the other bones their offsets.</param>
    /// <param name="first">The index of the keyframe that the blend starts from.</param>
    /// <param name="last">The index of the keyframe that the blend ends at; the keyframes between the two are removed.</param>
    /// <param name="count">The number of keyframes to insert after <paramref name="first"/>.</param>
    public static void Interpolate(List<KeyFrame> keyFrames, IReadOnlyList<WadBone> bones, int first, int last, int count)
    {
        var frame1 = keyFrames[first];
        var frame2 = keyFrames[last];

        if (last - first > 1)
            keyFrames.RemoveRange(first + 1, last - first - 1);

        for (int i = 0; i < count; i++)
        {
            var keyFrame = new KeyFrame();

            foreach (var bone in bones)
            {
                keyFrame.Rotations.Add(Vector3.Zero);
                keyFrame.Quaternions.Add(Quaternion.Identity);
                keyFrame.Translations.Add(frame1.Translations[0] + bone.Translation);
                keyFrame.TranslationsMatrices.Add(Matrix4x4.CreateTranslation(frame1.Translations[0] + bone.Translation));
            }

            keyFrames.Insert(first + 1 + i, keyFrame);
        }

        float step = 1.0f / (count + 1);

        for (int i = 0; i < count; i++)
        {
            var keyFrame = keyFrames[first + i + 1];
            float amount = step * (i + 1);

            keyFrame.Translations[0] = Vector3.Lerp(frame1.Translations[0], frame2.Translations[0], amount);
            keyFrame.TranslationsMatrices[0] = Matrix4x4.CreateTranslation(keyFrame.Translations[0]);

            for (int j = 0; j < keyFrame.Quaternions.Count; j++)
            {
                keyFrame.Quaternions[j] = Quaternion.Slerp(frame1.Quaternions[j], frame2.Quaternions[j], amount);
                keyFrame.Rotations[j] = MathC.QuaternionToEuler(keyFrame.Quaternions[j]);
            }

            var minimum = Vector3.Lerp(frame1.BoundingBox.Minimum, frame2.BoundingBox.Minimum, amount);
            var maximum = Vector3.Lerp(frame1.BoundingBox.Maximum, frame2.BoundingBox.Maximum, amount);
            keyFrame.BoundingBox = new BoundingBox(minimum, maximum);
        }
    }

    /// <summary>
    /// Reverses the keyframes from <paramref name="start"/> up to, not including, <paramref name="end"/>, and moves the frame of every frame-based anim command in the range to
    /// its mirrored place.
    /// </summary>
    /// <param name="keyFrames">The keyframes of the animation.</param>
    /// <param name="animation">The animation whose anim commands follow.</param>
    /// <param name="start">The first keyframe of the range.</param>
    /// <param name="end">The keyframe after the range.</param>
    public static void Reverse(List<KeyFrame> keyFrames, WadAnimation animation, int start, int end)
    {
        keyFrames.Reverse(start, end - start);

        foreach (var command in animation.AnimCommands)
        {
            if (command.FrameBased && command.Parameter1 >= start && command.Parameter1 <= end)
                command.Parameter1 = (short)((animation.FrameRate * end) - (command.Parameter1 - (animation.FrameRate * start)));
        }
    }

    /// <summary>
    /// Gets a value indicating whether the root of most keyframes is turned a quarter turn off the identity, so that a mirror of the animation pairs the bones across the depth
    /// axis instead of the width axis.
    /// </summary>
    /// <param name="keyFrames">The keyframes of the animation; there is at least one.</param>
    /// <returns>Whether the mirror flips the depth axis.</returns>
    public static bool MirrorFlipsDepth(IReadOnlyList<KeyFrame> keyFrames)
    {
        float turnedFrames = 0;

        foreach (var keyFrame in keyFrames)
            turnedFrames += Math.Abs((Math.Round(MathC.RadToDeg(keyFrame.Rotations[0]).Y / 90.0f) * 90.0f) % 180.0f) != 0 ? 1 : 0;

        return turnedFrames / keyFrames.Count > 0.5f;
    }

    /// <summary>
    /// Mirrors the keyframes from <paramref name="start"/> to <paramref name="end"/>, both included, across the width axis: the root position and the bounding box flip their
    /// width, the bones of each pair swap their rotations and every rotation turns the other way.
    /// </summary>
    /// <param name="keyFrames">The keyframes of the animation.</param>
    /// <param name="bonePairs">The pairs of mirrored bones; a bone without a partner has <c>-1</c> as its second index.</param>
    /// <param name="start">The first keyframe of the range.</param>
    /// <param name="end">The last keyframe of the range.</param>
    public static void Mirror(IReadOnlyList<KeyFrame> keyFrames, IReadOnlyList<int[]> bonePairs, int start, int end)
    {
        for (int i = start; i <= end; i++)
        {
            var frame = keyFrames[i];
            frame.Translations[0] = new Vector3(-frame.Translations[0].X, frame.Translations[0].Y, frame.Translations[0].Z);

            var minimum = new Vector3(-frame.BoundingBox.Minimum.X, frame.BoundingBox.Minimum.Y, frame.BoundingBox.Minimum.Z);
            var maximum = new Vector3(-frame.BoundingBox.Maximum.X, frame.BoundingBox.Maximum.Y, frame.BoundingBox.Maximum.Z);
            frame.BoundingBox = new BoundingBox(minimum, maximum);

            foreach (var pair in bonePairs)
            {
                if (pair[1] != -1)
                {
                    var rotation1 = MirroredRotation(frame.Rotations[pair[1]]);
                    var rotation2 = MirroredRotation(frame.Rotations[pair[0]]);

                    SetRotation(frame, pair[0], rotation1);
                    SetRotation(frame, pair[1], rotation2);
                }
                else
                {
                    SetRotation(frame, pair[0], MirroredRotation(frame.Rotations[pair[0]]));
                }
            }
        }
    }

    /// <summary>Removes the last keyframe and every <paramref name="step"/>th keyframe before it.</summary>
    /// <param name="keyFrames">The keyframes of the animation.</param>
    /// <param name="step">The distance between two removed keyframes, greater than one.</param>
    public static void DeleteEveryNth(List<KeyFrame> keyFrames, int step)
    {
        for (int i = keyFrames.Count - 1; i >= 0; i -= step)
            keyFrames.RemoveAt(i);
    }

    /// <summary>Multiplies the frame of every frame-based anim command, after each keyframe gained <paramref name="factor"/> - 1 keyframes.</summary>
    /// <param name="animation">The animation.</param>
    /// <param name="factor">The factor of the frame count.</param>
    public static void ScaleCommandFrames(WadAnimation animation, int factor)
    {
        foreach (var command in animation.AnimCommands)
        {
            if (command.FrameBased)
                command.Parameter1 *= (short)factor;
        }
    }

    private static Vector3 MirroredRotation(Vector3 rotation)
    {
        var degrees = MathC.RadToDeg(rotation);
        return MathC.DegToRad(new Vector3(degrees.X, (360.0f - degrees.Y) % 360.0f, (360.0f - degrees.Z) % 360.0f));
    }

    private static void SetRotation(KeyFrame frame, int bone, Vector3 rotation)
    {
        frame.Rotations[bone] = rotation;
        frame.Quaternions[bone] = Quaternion.CreateFromYawPitchRoll(rotation.Y, rotation.X, rotation.Z);
    }
}
