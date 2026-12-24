#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using TombLib.LevelData.Engines;
using TombLib.Types;
using TombLib.Wad;

namespace WadTool.Operations;

/// <summary>One state change of an animation as one row of the state changes editor: a state and one dispatch of it.</summary>
/// <param name="StateId">The state that the dispatch belongs to.</param>
/// <param name="LowFrame">The first game frame of the animation where the state change can happen.</param>
/// <param name="HighFrame">The last game frame of the animation where the state change can happen.</param>
/// <param name="NextAnimation">The index of the animation that follows.</param>
/// <param name="NextLowFrame">The first game frame of the next animation where it may start.</param>
/// <param name="NextHighFrame">The last game frame of the next animation where it may start (TombEngine), or <see langword="null"/> for the next low frame.</param>
/// <param name="BlendFrames">The number of game frames of the blend into the next animation (TombEngine), or <see langword="null"/> for none.</param>
/// <param name="BlendCurve">The curve of the blend (TombEngine), or <see langword="null"/> for the linear curve.</param>
public sealed record DispatchValues(
    int StateId,
    int LowFrame,
    int HighFrame,
    int NextAnimation,
    int NextLowFrame,
    int? NextHighFrame = null,
    int? BlendFrames = null,
    BezierCurve2? BlendCurve = null);

/// <summary>
/// The edit of the state changes of an animation that the state changes editor makes, without the editor: the rows replace the state changes, with the limits of the editor
/// (<see cref="WadStateChangeLimits"/>), and the rows of one state become the dispatches of one state change in the order of the rows.
/// </summary>
internal static class WadStateChangeEdits
{
    /// <summary>Groups dispatches into state changes as the state changes editor saves them: one state change per state, in the order in which the states first appear.</summary>
    /// <param name="dispatches">The dispatches, each with its state, in the order of the rows.</param>
    /// <returns>The state changes.</returns>
    public static List<WadStateChange> Group(IEnumerable<(int StateId, WadAnimDispatch Dispatch)> dispatches)
    {
        var changes = new List<WadStateChange>();
        var byState = new Dictionary<int, WadStateChange>();

        foreach (var (stateId, dispatch) in dispatches)
        {
            if (!byState.TryGetValue(stateId, out var change))
            {
                change = new WadStateChange { StateId = (ushort)stateId };
                byState.Add(stateId, change);
                changes.Add(change);
            }

            change.Dispatches.Add(dispatch);
        }

        return changes;
    }

    /// <summary>Makes a copy of a moveable whose animation has other state changes.</summary>
    /// <param name="moveable">The moveable.</param>
    /// <param name="index">The index of the animation.</param>
    /// <param name="rows">The new state changes, one row per dispatch; they replace all state changes of the animation.</param>
    /// <param name="hasBlending">Whether the engine of the wad has the next high frame and the blend of a dispatch (<see cref="WadRules.HasAnimationBlending"/>).</param>
    /// <param name="clamp">Whether the frames and the next animation are held to the animations, as the option to clamp the state change values of the editor does.</param>
    /// <returns>The copy, or <see langword="null"/> when nothing would change.</returns>
    /// <exception cref="ArgumentException">The index or a value is out of its range, or a row gives a value that only TombEngine has.</exception>
    public static WadMoveable? WithStateChanges(WadMoveable moveable, int index, IReadOnlyList<DispatchValues> rows, bool hasBlending, bool clamp)
    {
        WadAnimationEdits.RequireIndex(moveable, index);

        int FramesOf(int animation)
            => animation >= 0 && animation < moveable.Animations.Count ? moveable.Animations[animation].GetRealNumberOfFrames() : -1;

        var dispatches = new List<(int, WadAnimDispatch)>();

        for (int i = 0; i < rows.Count; i++)
            dispatches.Add((rows[i].StateId, ToDispatch(rows[i], i, moveable.Animations.Count, FramesOf(index), FramesOf, hasBlending, clamp)));

        var original = moveable.Animations[index];
        var changes = Group(dispatches);

        // Another game has no use for the next high frame and the blend, so values of them that the wad kept are no change.
        if (Same(original.StateChanges, changes, hasBlending))
            return null;

        var animation = original.Clone();
        animation.StateChanges.Clear();
        animation.StateChanges.AddRange(changes);

        var copy = WadObjectEdits.CopyMoveable(moveable);
        copy.Animations[index] = animation;

        return copy;
    }

    private static WadAnimDispatch ToDispatch(DispatchValues row, int number, int animationCount, int currentFrames, Func<int, int> framesOf, bool hasBlending, bool clamp)
    {
        string where = "State change " + number + ": ";

        if (!hasBlending && (row.NextHighFrame is not null || row.BlendFrames is not null || row.BlendCurve is not null))
            throw new ArgumentException(where + "nextHighFrame, blendFrames and blendCurve are only for a wad of TombEngine.");

        // A wad of another game keeps the next high frame at the next low frame, as a new dispatch has it.
        int nextHighFrame = row.NextHighFrame ?? row.NextLowFrame;

        RequireRange(where, "state id", row.StateId, WadStateChangeLimits.Maximum);
        RequireRange(where, "next animation", row.NextAnimation, WadStateChangeLimits.NextAnimation(animationCount));

        if (clamp)
        {
            RequireRange(where, "low frame", row.LowFrame, WadStateChangeLimits.LowFrame(row.HighFrame, framesOf));
            RequireRange(where, "high frame", row.HighFrame, WadStateChangeLimits.HighFrame(currentFrames));
            RequireRange(where, "next low frame", row.NextLowFrame, WadStateChangeLimits.NextLowFrame(hasBlending ? nextHighFrame : 0, row.NextAnimation, framesOf));
            RequireRange(where, "next high frame", nextHighFrame, WadStateChangeLimits.NextHighFrame(row.NextAnimation, framesOf));
        }
        else
        {
            RequireRange(where, "low frame", row.LowFrame, WadStateChangeLimits.Maximum);
            RequireRange(where, "high frame", row.HighFrame, WadStateChangeLimits.Maximum);
            RequireRange(where, "next low frame", row.NextLowFrame, WadStateChangeLimits.Maximum);
            RequireRange(where, "next high frame", nextHighFrame, WadStateChangeLimits.Maximum);
        }

        RequireRange(where, "number of blend frames", row.BlendFrames ?? 0, WadStateChangeLimits.Maximum);

        var curve = row.BlendCurve ?? BezierCurve2.Linear;

        if (!InUnitSquare(curve.StartHandle) || !InUnitSquare(curve.EndHandle))
            throw new ArgumentException(where + "the handles of the blend curve are from 0 to 1 on both axes, as the blend curve editor keeps them.");

        return new WadAnimDispatch((ushort)row.LowFrame, (ushort)row.HighFrame, (ushort)row.NextAnimation, (ushort)row.NextLowFrame)
        {
            NextHighFrame = (ushort)nextHighFrame,
            BlendFrames = (ushort)(row.BlendFrames ?? 0),
            BlendCurve = new BezierCurve2(BezierCurve2.Linear.Start, BezierCurve2.Linear.End, curve.StartHandle, curve.EndHandle)
        };
    }

    private static void RequireRange(string where, string what, int value, int limit)
    {
        int maximum = Math.Max(0, limit);

        if (value < 0 || value > maximum)
            throw new ArgumentException(where + "the " + what + " is from 0 to " + maximum + ", not " + value + ".");
    }

    private static bool InUnitSquare(Vector2 point)
        => point.X is >= 0.0f and <= 1.0f && point.Y is >= 0.0f and <= 1.0f;

    internal static bool Same(IReadOnlyList<WadStateChange> first, IReadOnlyList<WadStateChange> second, bool hasBlending)
    {
        if (first.Count != second.Count)
            return false;

        for (int i = 0; i < first.Count; i++)
        {
            if (first[i].StateId != second[i].StateId || first[i].Dispatches.Count != second[i].Dispatches.Count)
                return false;

            if (first[i].Dispatches.Where((dispatch, d) => !Same(dispatch, second[i].Dispatches[d], hasBlending)).Any())
                return false;
        }

        return true;
    }

    private static bool Same(WadAnimDispatch first, WadAnimDispatch second, bool hasBlending)
        => first.InFrame == second.InFrame
            && first.OutFrame == second.OutFrame
            && first.NextAnimation == second.NextAnimation
            && first.NextLowFrame == second.NextLowFrame
            && (!hasBlending || SameBlend(first, second));

    private static bool SameBlend(WadAnimDispatch first, WadAnimDispatch second)
        => first.NextHighFrame == second.NextHighFrame
            && first.BlendFrames == second.BlendFrames
            && first.BlendCurve.StartHandle == second.BlendCurve.StartHandle
            && first.BlendCurve.EndHandle == second.BlendCurve.EndHandle
            && first.BlendCurve.Start == second.BlendCurve.Start
            && first.BlendCurve.End == second.BlendCurve.End;
}
