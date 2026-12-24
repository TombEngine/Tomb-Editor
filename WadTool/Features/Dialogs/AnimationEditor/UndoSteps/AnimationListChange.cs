#nullable enable

using System.Collections.Generic;
using System.Linq;
using TombLib.Graphics;

namespace WadTool.Features.Dialogs.AnimEditor.UndoSteps;

/// <summary>
/// Makes one undo step of a change of the list of animations. It is made before the change, and compares the list when the change is done: animations that came, went or moved, and
/// links that follow them.
/// </summary>
internal sealed class AnimationListChange
{
    private readonly AnimationEditor _editor;
    private readonly AnimationListSelection _selection;
    private readonly AnimationNode[] _animations;
    private readonly AnimationLinks[] _links;
    private readonly AnimationNode?[] _copies;
    private readonly int _current;
    private readonly IReadOnlyList<int> _selected;

    /// <summary>Initializes a new instance of the <see cref="AnimationListChange"/> class with the list as it is now.</summary>
    /// <param name="editor">The editor.</param>
    /// <param name="selection">The selection of the list.</param>
    public AnimationListChange(AnimationEditor editor, AnimationListSelection selection)
    {
        _editor = editor;
        _selection = selection;
        _animations = [.. editor.Animations];
        _links = [.. _animations.Select(static node => AnimationLinks.Of(node.WadAnimation))];
        _copies = new AnimationNode?[_animations.Length];
        _current = editor.CurrentAnim?.Index ?? -1;
        _selected = AnimationListUndoInstance.GetIndexes(selection);
    }

    /// <summary>Keeps a copy of an animation before the change edits more of it than its links. A second call for the same animation does nothing.</summary>
    /// <param name="index">The index of the animation. One that the change added needs no copy.</param>
    public void Keep(int index)
    {
        if (index < _animations.Length)
            _copies[index] ??= _animations[index].Clone();
    }

    /// <summary>Pushes the undo step of the change.</summary>
    /// <returns><see langword="true"/> when the list, a link or a kept animation changed. Otherwise there is no step.</returns>
    public bool Push()
    {
        AnimationPlace[] places = [.. _animations.Select(GetPlace)];

        if (places.Length == _editor.Animations.Count && places.Index().All(static place => place.Item.CurrentIndex == place.Index && place.Item.Links is null))
            return false;

        _editor.UndoManager.Push(new AnimationListUndoInstance(_editor, _selection, _editor.Animations.Count, places, _current, _selected));

        return true;
    }

    private AnimationPlace GetPlace(AnimationNode node, int index)
    {
        if (_copies[index] is { } copy)
            return AnimationPlace.OfStored(copy, null);

        AnimationLinks? links = _links[index].AreIn(node.WadAnimation) ? null : _links[index];
        int currentIndex = _editor.Animations.IndexOf(node);

        return currentIndex < 0 ? AnimationPlace.OfStored(node, links) : AnimationPlace.OfCurrent(currentIndex, links);
    }
}
