#nullable enable

using System;
using System.Linq;

namespace TombLib.Wad.AnimationEditing;

/// <summary>
/// Makes what names a game frame of an animation follow an edit of its key frames (<see cref="KeyFrameEdits"/>): the frames of its animation commands, the ranges of its state changes, and the
/// next frames of the animations that lead to it.
/// </summary>
/// <remarks>Every method changes the commands and the dispatches in place, so the caller gives an animation with commands and dispatches of its own.</remarks>
public static class AnimationFrameLinks
{
    /// <summary>Moves the frame-based commands of an animation to the frames where the poses that they belong to are now.</summary>
    /// <param name="animation">The animation that was edited.</param>
    /// <param name="map">Where its game frames went.</param>
    public static void MoveCommands(WadAnimation animation, GameFrameMap map)
    {
        foreach (var command in animation.AnimCommands)
        {
            // A reversal leaves a command past the last frame, which never runs, where it is.
            if (command.FrameBased && (!map.IsReversed || command.Parameter1 <= map.OldLast))
                command.Parameter1 = (short)Math.Min(map.Move(command.Parameter1), short.MaxValue);
        }
    }

    /// <summary>
    /// Moves the ranges of the state changes of an animation to the frames where their poses are now. A range whose frames were all deleted keeps the one frame that took their place. A reversal
    /// turns only the ranges around that lie in it wholly, because the poses of another range are no longer in one piece.
    /// </summary>
    /// <param name="animation">The animation that was edited.</param>
    /// <param name="map">Where its game frames went.</param>
    /// <returns>The number of ranges whose frames were all deleted.</returns>
    public static int MoveRanges(WadAnimation animation, GameFrameMap map)
    {
        int emptied = 0;

        foreach (var dispatch in animation.StateChanges.SelectMany(static change => change.Dispatches))
        {
            int first = map.Move(dispatch.InFrame);
            int last = map.MoveLast(dispatch.OutFrame);

            if (map.IsReversed)
            {
                // The frame after the last one, which some wads use as the end of a range, stands for the last one.
                int oldLast = Math.Min(dispatch.OutFrame, map.OldLast);

                (first, last) = (map.Move(oldLast), first);

                if (last - first != oldLast - dispatch.InFrame)
                    continue;
            }
            else if (dispatch.InFrame <= dispatch.OutFrame && map.IsDeleted(dispatch.InFrame, dispatch.OutFrame))
            {
                last = first;
                emptied++;
            }

            dispatch.InFrame = ToFrame(first);
            dispatch.OutFrame = ToFrame(last);
        }

        return emptied;
    }

    /// <summary>Gets whether an animation leads to another one: by its next animation or by a state change.</summary>
    /// <param name="animation">The animation.</param>
    /// <param name="target">The index of the other animation.</param>
    /// <returns><see langword="true"/> when it does.</returns>
    public static bool LeadsTo(WadAnimation animation, int target)
        => animation.NextAnimation == target || animation.StateChanges.Any(change => change.Dispatches.Any(dispatch => dispatch.NextAnimation == target));

    /// <summary>
    /// Moves the next frames of an animation that lead to an animation that was edited. A link to the first frame still leads to the first frame, and a reversal moves no link: an animation
    /// that starts another one starts it at the same time as before.
    /// </summary>
    /// <param name="animation">The animation whose links follow, which may be the edited animation itself.</param>
    /// <param name="target">The index of the edited animation.</param>
    /// <param name="map">Where the game frames of the edited animation went.</param>
    /// <returns><see langword="true"/> when a link changed.</returns>
    public static bool MoveLinks(WadAnimation animation, int target, GameFrameMap map)
    {
        if (map.IsReversed)
            return false;

        bool changed = false;

        if (animation.NextAnimation == target)
            animation.NextFrame = Move(animation.NextFrame);

        foreach (var dispatch in animation.StateChanges.SelectMany(static change => change.Dispatches).Where(dispatch => dispatch.NextAnimation == target))
        {
            dispatch.NextLowFrame = Move(dispatch.NextLowFrame);
            dispatch.NextHighFrame = Move(dispatch.NextHighFrame);
        }

        return changed;

        ushort Move(ushort frame)
        {
            ushort moved = frame == 0 ? frame : ToFrame(map.Move(frame));

            changed |= moved != frame;

            return moved;
        }
    }

    /// <summary>Limits a frame to what the wad stores.</summary>
    /// <param name="frame">The frame.</param>
    /// <returns>The frame as it is stored.</returns>
    internal static ushort ToFrame(int frame)
        => (ushort)Math.Clamp(frame, 0, ushort.MaxValue);
}
