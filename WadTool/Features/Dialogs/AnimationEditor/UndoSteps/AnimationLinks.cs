#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using TombLib.Wad;

namespace WadTool.Features.Dialogs.AnimEditor.UndoSteps;

/// <summary>What an animation leads to in the list of animations: the animation and the frame that follow it, and the ones that its state changes go to.</summary>
internal sealed class AnimationLinks
{
    private readonly (ushort Animation, ushort LowFrame, ushort HighFrame)[] _links;

    private AnimationLinks((ushort Animation, ushort LowFrame, ushort HighFrame)[] links) => _links = links;

    /// <summary>Reads the links of an animation.</summary>
    /// <param name="animation">The animation.</param>
    /// <returns>The links.</returns>
    public static AnimationLinks Of(WadAnimation animation) => new(
    [
        (animation.NextAnimation, animation.NextFrame, 0),
        .. GetDispatches(animation).Select(static dispatch => (dispatch.NextAnimation, dispatch.NextLowFrame, dispatch.NextHighFrame))
    ]);

    /// <summary>Compares the links with the ones that an animation has now.</summary>
    /// <param name="animation">The animation.</param>
    /// <returns><see langword="true"/> when they are the same.</returns>
    public bool AreIn(WadAnimation animation) => _links.AsSpan().SequenceEqual(Of(animation)._links);

    /// <summary>Finds out whether an animation has a place for each link.</summary>
    /// <param name="animation">The animation.</param>
    /// <returns><see langword="true"/> when <see cref="WriteTo"/> can write the links.</returns>
    public bool Fit(WadAnimation animation) => _links.Length == GetDispatches(animation).Count() + 1;

    /// <summary>Writes the links to an animation that has the state changes they were read from.</summary>
    /// <param name="animation">The animation.</param>
    public void WriteTo(WadAnimation animation)
    {
        (animation.NextAnimation, animation.NextFrame, _) = _links[0];

        foreach ((WadAnimDispatch dispatch, var link) in GetDispatches(animation).Zip(_links.Skip(1)))
            (dispatch.NextAnimation, dispatch.NextLowFrame, dispatch.NextHighFrame) = link;
    }

    private static IEnumerable<WadAnimDispatch> GetDispatches(WadAnimation animation)
        => animation.StateChanges.SelectMany(static change => change.Dispatches);
}
