#nullable enable

using System;

namespace TombLib.Wad.AnimationEditing;

/// <summary>
/// Where the game frames of an animation went in an edit of its key frames, so that what names a frame can follow: the end frame, the animation commands, the ranges of the state changes and
/// the links of other animations. <see cref="KeyFrameEdits"/> makes one per edit, and <see cref="AnimationFrameLinks"/> applies it.
/// </summary>
/// <remarks>
/// A game frame follows the pose that it shows. A frame that the edit deleted goes to the pose that took its place: the pose after it for a frame that starts something
/// (<see cref="Move"/>) and the pose before it for a frame that ends something (<see cref="MoveLast"/>). A frame past the last one keeps its distance to the last one.
/// </remarks>
public sealed class GameFrameMap
{
    private readonly Func<int, int> _move;
    private readonly Func<int, int> _moveLast;
    private readonly int _frameRate;

    private GameFrameMap(int oldLast, int newLast, int frameRate, Func<int, int> move, Func<int, int>? moveLast = null, bool isReversed = false)
    {
        OldLast = oldLast;
        NewLast = newLast;
        IsReversed = isReversed;
        _frameRate = frameRate;
        _move = move;
        _moveLast = moveLast ?? move;
    }

    /// <summary>Gets the last game frame of the key frames before the edit, or 0 without key frames.</summary>
    public int OldLast { get; }

    /// <summary>Gets the last game frame of the key frames after the edit, or 0 without key frames.</summary>
    public int NewLast { get; }

    /// <summary>Gets a value indicating whether the edit turned a range around, so the first frame of the range is its last one now.</summary>
    public bool IsReversed { get; }

    /// <summary>Gets the frame that a frame moved to; a deleted frame goes to the frame after it.</summary>
    /// <param name="frame">The game frame before the edit, not negative.</param>
    /// <returns>The game frame after the edit.</returns>
    public int Move(int frame)
        => Limit(_move, frame);

    /// <summary>Gets the frame that the last frame of a range moved to; a deleted frame goes to the frame before it.</summary>
    /// <param name="frame">The game frame before the edit, not negative.</param>
    /// <returns>The game frame after the edit.</returns>
    public int MoveLast(int frame)
        => Limit(_moveLast, frame);

    /// <summary>Gets a value indicating whether the edit deleted every frame of a range.</summary>
    /// <param name="first">The first game frame of the range before the edit.</param>
    /// <param name="last">The last game frame of the range before the edit, not below <paramref name="first"/>. Many ranges end after the last frame of their animation.</param>
    /// <returns><see langword="true"/> when no frame of the range is left.</returns>
    public bool IsDeleted(int first, int last)
        => !IsReversed && first <= OldLast && Apply(_move, first) > Apply(_moveLast, Math.Min(last, OldLast));

    /// <summary>Gets the end frame of the animation after the edit: an animation that played to its end still does (<see cref="PlaysToEnd"/>), and one that ended earlier ends at the same pose.</summary>
    /// <param name="endFrame">The end frame before the edit.</param>
    /// <returns>The end frame after the edit.</returns>
    /// <remarks>
    /// Many animations end a game frame before their last key frame, so that a loop does not show the same pose twice. Such an end keeps its distance to the last key frame, unless the pose
    /// that it showed is later.
    /// </remarks>
    internal int MoveEnd(int endFrame)
    {
        int distance = Math.Max(OldLast - endFrame, 0);
        int end = MoveLast(Math.Min(endFrame, OldLast));

        return PlaysToEnd(endFrame, OldLast, _frameRate) ? Math.Max(end, NewLast - distance) : end;
    }

    /// <summary>
    /// Gets a value indicating whether an end frame counts as the end of the key frames: it lies in the blend to the last key frame, or one game frame before that key frame, which at a frame
    /// rate of one is the key frame before the last one.
    /// </summary>
    /// <param name="endFrame">The end frame.</param>
    /// <param name="lastFrame">The game frame of the last key frame.</param>
    /// <param name="frameRate">The game frames per key frame.</param>
    /// <returns><see langword="false"/> when the animation ends earlier.</returns>
    internal static bool PlaysToEnd(int endFrame, int lastFrame, int frameRate)
        => lastFrame - endFrame < Math.Max(frameRate, 2);

    /// <summary>Makes the map of an edit that puts every key frame at a place of the new animation, and the game frames between two key frames evenly between their places.</summary>
    /// <param name="places">The place of each old key frame, counted in new key frames and not falling; a place may lie between two new key frames.</param>
    /// <param name="frameRate">The game frames per key frame before the edit.</param>
    /// <param name="newFrameRate">The game frames per key frame after the edit.</param>
    /// <param name="newKeyFrameCount">The number of key frames after the edit.</param>
    /// <param name="lastPlaces">The places for the frames that end something, or <see langword="null"/> when they are the same. A place of -1 means that no key frame is left there or before.</param>
    /// <returns>The map.</returns>
    internal static GameFrameMap FromPlaces(double[] places, int frameRate, int newFrameRate, int newKeyFrameCount, double[]? lastPlaces = null)
    {
        // A broken wad can have a frame rate of zero; every key frame counts as one game frame then.
        frameRate = Math.Max(frameRate, 1);
        newFrameRate = Math.Max(newFrameRate, 1);

        return new GameFrameMap(
            LastFrame(places.Length, frameRate),
            LastFrame(newKeyFrameCount, newFrameRate),
            frameRate,
            MoveBy(places),
            lastPlaces is null ? null : MoveBy(lastPlaces));

        Func<int, int> MoveBy(double[] keyFramePlaces) => frame =>
        {
            int keyFrame = frame / frameRate;

            if (keyFrame >= keyFramePlaces.Length)
                return 0;

            double place = keyFramePlaces[keyFrame];

            if (keyFrame + 1 < keyFramePlaces.Length)
                place += (keyFramePlaces[keyFrame + 1] - place) * (frame % frameRate) / frameRate;

            return (int)Math.Round(place * newFrameRate, MidpointRounding.AwayFromZero);
        };
    }

    /// <summary>Makes the map of an edit that turned a range of key frames around.</summary>
    /// <param name="keyFrameCount">The number of key frames.</param>
    /// <param name="frameRate">The game frames per key frame.</param>
    /// <param name="first">The first key frame of the range.</param>
    /// <param name="last">The last key frame of the range.</param>
    /// <returns>The map.</returns>
    internal static GameFrameMap FromReversal(int keyFrameCount, int frameRate, int first, int last)
    {
        frameRate = Math.Max(frameRate, 1);

        int lastFrame = LastFrame(keyFrameCount, frameRate);
        int start = first * frameRate;
        int end = last * frameRate;

        return new GameFrameMap(lastFrame, lastFrame, frameRate, frame => frame < start || frame > end ? frame : start + end - frame, isReversed: true);
    }

    /// <summary>Makes the map of an edit that keeps the numbers of the game frames in an animation of another length. A frame past the new last one goes to the last one.</summary>
    /// <param name="keyFrameCount">The number of key frames before the edit.</param>
    /// <param name="frameRate">The game frames per key frame before the edit.</param>
    /// <param name="newKeyFrameCount">The number of key frames after the edit.</param>
    /// <param name="newFrameRate">The game frames per key frame after the edit.</param>
    /// <returns>The map.</returns>
    internal static GameFrameMap FromLengths(int keyFrameCount, int frameRate, int newKeyFrameCount, int newFrameRate)
        => new(LastFrame(keyFrameCount, frameRate), LastFrame(newKeyFrameCount, newFrameRate), Math.Max(frameRate, 1), static frame => frame);

    /// <summary>Gets the last game frame of an animation.</summary>
    /// <param name="keyFrameCount">The number of key frames.</param>
    /// <param name="frameRate">The game frames per key frame.</param>
    /// <returns>The frame of the last key frame, or 0 without key frames.</returns>
    internal static int LastFrame(int keyFrameCount, int frameRate)
        => Math.Max(keyFrameCount - 1, 0) * Math.Max(frameRate, 1);

    // A frame of the animation stays one: rounding must not take it past the last one, and an end before the start goes to the start.
    private int Limit(Func<int, int> move, int frame)
        => frame > OldLast ? Apply(move, frame) : Math.Clamp(Apply(move, frame), 0, NewLast);

    private int Apply(Func<int, int> move, int frame)
        => frame > OldLast ? NewLast + frame - OldLast : move(Math.Max(frame, 0));
}
