#nullable enable

using TombLib.Graphics;

namespace WadTool.Features.Dialogs.AnimEditor.UndoSteps;

/// <summary>
/// One animation of a list of animations that an undo step puts back. An animation that the current list has too is named by its index there, because the steps between replace the
/// animations by copies, and their list is the same again when the step is played.
/// </summary>
/// <param name="CurrentIndex">The index of the animation in the current list, or -1 when only the step has it.</param>
/// <param name="Stored">The animation when only the step has it.</param>
/// <param name="Links">The links that the animation gets, or <see langword="null"/> when it keeps its own.</param>
internal sealed record AnimationPlace(int CurrentIndex, AnimationNode? Stored, AnimationLinks? Links)
{
    /// <summary>Makes the place of an animation that the current list has.</summary>
    /// <param name="index">The index of the animation there.</param>
    /// <param name="links">The links that it gets, or <see langword="null"/> when it keeps its own.</param>
    /// <returns>The place.</returns>
    public static AnimationPlace OfCurrent(int index, AnimationLinks? links) => new(index, null, links);

    /// <summary>Makes the place of an animation that only the step has.</summary>
    /// <param name="animation">The animation, which nothing else changes from now on.</param>
    /// <param name="links">The links that it gets, or <see langword="null"/> when it keeps its own.</param>
    /// <returns>The place.</returns>
    public static AnimationPlace OfStored(AnimationNode animation, AnimationLinks? links) => new(-1, animation, links);
}
