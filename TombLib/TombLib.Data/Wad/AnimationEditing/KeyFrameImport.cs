#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace TombLib.Wad.AnimationEditing;

/// <summary>What an import of key frames changed besides the key frames.</summary>
/// <param name="Map">Where the game frames went, for the links of other animations.</param>
/// <param name="FrameRate">The game frames per key frame after the import.</param>
/// <param name="OldFrameRate">The game frames per key frame before it.</param>
/// <param name="MovedCommands">The number of animation commands that were past the new end and are at the last frame now.</param>
/// <param name="ShortenedRanges">The number of ranges of state changes that reached past the new end and stop at the last frame now.</param>
/// <param name="KeepsOldBoxes">Whether the imported key frames had no collision boxes and got those of the old ones.</param>
public sealed record KeyFrameImportReport(GameFrameMap Map, int FrameRate, int OldFrameRate, int MovedCommands, int ShortenedRanges, bool KeepsOldBoxes);

/// <summary>
/// Puts the key frames of another animation, such as one of a file, in place of those of an animation, which keeps its name, state, speeds, state changes, commands and links.
/// </summary>
/// <remarks>
/// The numbers of the game frames stay: a sound at frame 5 stays at frame 5. What lies past a new, earlier end moves to the last frame, so nothing is lost and nothing names a frame that the
/// animation does not have. A range of a state change that covered the whole animation still does when the animation gets longer.
/// </remarks>
public static class KeyFrameImport
{
    /// <summary>Replaces the key frames.</summary>
    /// <param name="animation">The animation, whose commands and dispatches are its own and are changed in place.</param>
    /// <param name="source">The animation with the new key frames, at least one, which <paramref name="animation"/> owns after the import.</param>
    /// <param name="hasTiming">
    /// Whether the frame rate, the end frame and the collision boxes of <paramref name="source"/> are real. A model file has none: the animation keeps its frame rate then, unless the file has one
    /// key frame for each game frame of the animation, as 3D programs write it.
    /// </param>
    /// <returns>What changed. The caller moves the links of the animations that lead to this one with the map.</returns>
    public static KeyFrameImportReport Import(WadAnimation animation, WadAnimation source, bool hasTiming)
    {
        var old = animation.KeyFrames.ToList();
        int oldRate = animation.FrameRate;
        int newRate = GetFrameRate(animation, source, hasTiming);
        var map = GameFrameMap.FromLengths(old.Count, oldRate, source.KeyFrames.Count, newRate);
        bool playsToEnd = KeyFrameEdits.PlaysToEnd(animation);
        int distance = Math.Max(map.OldLast - animation.EndFrame, 0);

        var whole = animation.StateChanges
            .SelectMany(static change => change.Dispatches)
            .Where(dispatch => dispatch.InFrame == 0 && dispatch.OutFrame >= Math.Min(animation.EndFrame, map.OldLast))
            .Select(static dispatch => (Dispatch: dispatch, OldOutFrame: (int)dispatch.OutFrame))
            .ToList();

        int movedCommands = animation.AnimCommands.Count(command => command.FrameBased && command.Parameter1 <= map.OldLast && command.Parameter1 > map.NewLast);
        int shortened = animation.StateChanges.SelectMany(static change => change.Dispatches).Count(dispatch => dispatch.InFrame > 0 && dispatch.OutFrame <= map.OldLast && dispatch.OutFrame > map.NewLast);

        AnimationFrameLinks.MoveCommands(animation, map);
        _ = AnimationFrameLinks.MoveRanges(animation, map);

        foreach (var (dispatch, oldOutFrame) in whole)
            dispatch.OutFrame = AnimationFrameLinks.ToFrame(map.NewLast + oldOutFrame - map.OldLast);

        animation.KeyFrames.Clear();
        animation.KeyFrames.AddRange(hasTiming ? source.KeyFrames : source.KeyFrames.Select((keyFrame, index) => WithBox(keyFrame, old, (double)index * newRate / Math.Max(oldRate, 1))));
        animation.FrameRate = (byte)newRate;
        animation.EndFrame = AnimationFrameLinks.ToFrame(hasTiming ? source.EndFrame : playsToEnd ? map.NewLast - distance : Math.Min(animation.EndFrame, map.NewLast));

        return new(map, newRate, oldRate, movedCommands, shortened, !hasTiming && old.Count > 0);
    }

    /// <summary>Gets the frame rate that an animation has after an import.</summary>
    /// <param name="animation">The animation before the import.</param>
    /// <param name="source">The animation with the new key frames.</param>
    /// <param name="hasTiming">Whether the frame rate of <paramref name="source"/> is real.</param>
    /// <returns>The game frames per key frame.</returns>
    public static int GetFrameRate(WadAnimation animation, WadAnimation source, bool hasTiming)
    {
        if (hasTiming)
            return source.FrameRate;

        int oldCount = animation.KeyFrames.Count;
        bool hasEveryGameFrame = source.KeyFrames.Count != oldCount && source.KeyFrames.Count - 1 == GameFrameMap.LastFrame(oldCount, animation.FrameRate);

        return hasEveryGameFrame ? 1 : animation.FrameRate;
    }

    // The game blends the boxes of two key frames, so a frame between them gets the box that it had.
    private static WadKeyFrame WithBox(WadKeyFrame keyFrame, IReadOnlyList<WadKeyFrame> old, double place)
    {
        if (old.Count == 0)
            return keyFrame;

        int index = Math.Min((int)place, old.Count - 1);
        var from = old[index].BoundingBox;
        var to = old[Math.Min(index + 1, old.Count - 1)].BoundingBox;
        float amount = Math.Clamp((float)(place - index), 0.0f, 1.0f);

        return KeyFrameEdits.Create(
            keyFrame.Offset,
            new BoundingBox(Vector3.Lerp(from.Minimum, to.Minimum, amount), Vector3.Lerp(from.Maximum, to.Maximum, amount)),
            keyFrame.Angles);
    }
}
