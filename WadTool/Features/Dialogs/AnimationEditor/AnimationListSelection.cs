#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using TombLib.Graphics;

namespace WadTool.Features.Dialogs.AnimEditor;

/// <summary>Holds the animations that the user selected in the animation list, also the ones that the filter hides now.</summary>
public sealed class AnimationListSelection
{
    private readonly IReadOnlyCollection<AnimListItem> _shownItems;
    private readonly Func<bool> _isCurrentShown;

    private List<AnimationNode> _selected = [];
    private bool _isFiltering;

    /// <summary>Initializes a new instance of the <see cref="AnimationListSelection"/> class.</summary>
    /// <param name="shownItems">The rows that the list shows.</param>
    /// <param name="isCurrentShown">Whether the list shows the current animation. The list has no selection without it.</param>
    public AnimationListSelection(IReadOnlyCollection<AnimListItem> shownItems, Func<bool> isCurrentShown)
    {
        _shownItems = shownItems;
        _isCurrentShown = isCurrentShown;
    }

    /// <summary>Raised after the filter changed the rows, with the ones that the list selects again.</summary>
    public event Action<IReadOnlyList<AnimListItem>>? Filtered;

    /// <summary>Gets the selected animations that the list shows.</summary>
    public List<AnimationNode> Shown => _isCurrentShown() ? [.. _selected.Where(node => _shownItems.Any(item => ReferenceEquals(item.Node, node)))] : [];

    /// <summary>Takes the selected rows of the list. A row that the filter hides leaves the selection of the list, but not the one of the user.</summary>
    /// <param name="items">The selected rows.</param>
    public void Set(IEnumerable<AnimListItem> items)
    {
        if (!_isFiltering)
            _selected = [.. items.Select(static item => item.Node)];
    }

    /// <summary>Filters the list and keeps the selection of the user.</summary>
    /// <param name="filter">Changes the rows.</param>
    public void KeepWhile(Action filter)
    {
        _isFiltering = true;

        try
        {
            filter();

            List<AnimationNode> shown = Shown;

            Filtered?.Invoke([.. _shownItems.Where(item => shown.Contains(item.Node))]);
        }
        finally
        {
            _isFiltering = false;
        }
    }
}
