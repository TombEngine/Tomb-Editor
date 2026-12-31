#nullable enable

using CommunityToolkit.Mvvm.Messaging;
using System.Collections.Generic;
using System.Linq;
using TombLib.Graphics;
using WadTool.Editors;

namespace WadTool.Features.Dialogs.AnimEditor.UndoSteps;

/// <summary>
/// Puts the list of animations back with the links between them and the selection. The step holds only the animations that the current list does not have, and the links that differ.
/// </summary>
internal sealed class AnimationListUndoInstance : AnimationEditorUndoRedoInstance
{
    /// <summary>Initializes a new instance of the <see cref="AnimationListUndoInstance"/> class.</summary>
    /// <param name="parent">The editor.</param>
    /// <param name="selection">The selection of the list.</param>
    /// <param name="listCount">The number of animations of the list that the step is played on.</param>
    /// <param name="places">The animations that the list gets.</param>
    /// <param name="current">The index of the animation that becomes the current one, or -1 for none.</param>
    /// <param name="selected">The indexes of the animations that are selected in the list then.</param>
    public AnimationListUndoInstance(AnimationEditor parent, AnimationListSelection selection, int listCount, IReadOnlyList<AnimationPlace> places, int current, IReadOnlyList<int> selected)
        : base(parent)
    {
        AnimCount = listCount;

        Valid = () => Parent.Animations.Count == AnimCount &&
                      places.All(place => place.Stored is not null || place.Links?.Fit(Parent.Animations[place.CurrentIndex].WadAnimation) != false);

        RedoInstance = () => new AnimationListUndoInstance(Parent, selection, places.Count, Invert(Parent.Animations, places),
            Parent.CurrentAnim?.Index ?? -1, GetIndexes(selection));

        UndoAction = () =>
        {
            AnimationNode[] animations = [.. places.Select(place => place.Stored ?? Parent.Animations[place.CurrentIndex])];

            for (int i = 0; i < animations.Length; i++)
            {
                animations[i].Index = i;
                places[i].Links?.WriteTo(animations[i].WadAnimation);
            }

            Parent.Animations.Clear();
            Parent.Animations.AddRange(animations);
            Parent.Messenger.Send(new AnimationListChangedMessage(current < 0 ? null : animations[current], [.. selected.Select(index => animations[index])]));
        };
    }

    /// <summary>Gets the animations that are selected in the list.</summary>
    /// <param name="selection">The selection of the list.</param>
    /// <returns>The indexes.</returns>
    public static IReadOnlyList<int> GetIndexes(AnimationListSelection selection) => [.. selection.Shown.Select(static node => node.Index)];

    // The places that bring the current list back after a step changed it to the given places.
    private static AnimationPlace[] Invert(List<AnimationNode> animations, IReadOnlyList<AnimationPlace> places)
    {
        AnimationPlace[] inverse = [.. animations.Select(static node => AnimationPlace.OfStored(node, null))];

        for (int i = 0; i < places.Count; i++)
        {
            if (places[i].Stored is null)
                inverse[places[i].CurrentIndex] = AnimationPlace.OfCurrent(i, places[i].Links is null ? null : AnimationLinks.Of(animations[places[i].CurrentIndex].WadAnimation));
        }

        return inverse;
    }
}
