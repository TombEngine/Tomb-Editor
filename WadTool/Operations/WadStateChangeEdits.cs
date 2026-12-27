#nullable enable

using System.Collections.Generic;
using System.Linq;
using TombLib.Wad;

namespace WadTool.Operations;

/// <summary>
/// Makes the state changes of an animation from the rows of the state changes editor: the rows of one state become the dispatches of one state change in the order of the rows.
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

    internal static bool Same(IReadOnlyList<WadStateChange> first, IReadOnlyList<WadStateChange> second)
    {
        if (first.Count != second.Count)
            return false;

        for (int i = 0; i < first.Count; i++)
        {
            if (first[i].StateId != second[i].StateId || first[i].Dispatches.Count != second[i].Dispatches.Count)
                return false;

            if (first[i].Dispatches.Where((dispatch, d) => !Same(dispatch, second[i].Dispatches[d])).Any())
                return false;
        }

        return true;
    }

    private static bool Same(WadAnimDispatch first, WadAnimDispatch second)
        => first.InFrame == second.InFrame
            && first.OutFrame == second.OutFrame
            && first.NextAnimation == second.NextAnimation
            && first.NextLowFrame == second.NextLowFrame
            && first.NextHighFrame == second.NextHighFrame
            && first.BlendFrames == second.BlendFrames
            && first.BlendCurve.StartHandle == second.BlendCurve.StartHandle
            && first.BlendCurve.EndHandle == second.BlendCurve.EndHandle
            && first.BlendCurve.Start == second.BlendCurve.Start
            && first.BlendCurve.End == second.BlendCurve.End;
}
