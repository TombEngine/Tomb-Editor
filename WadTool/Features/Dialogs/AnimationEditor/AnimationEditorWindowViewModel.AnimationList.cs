#nullable enable

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Nickelony.Toolkit.MessageBox;
using System;
using System.Collections.Generic;
using System.Linq;
using TombLib.Graphics;
using TombLib.WPF;

namespace WadTool.Features.Dialogs.AnimEditor;

// Animation list: filtering, multi-selection and bulk deletion.
public partial class AnimationEditorWindowViewModel
{
    [ObservableProperty] private string _filterText = string.Empty;

    /// <summary>Gets the animations that the user selected in the list.</summary>
    public AnimationListSelection ListSelection { get; }

    // The filter only changes what the list shows: the current animation, a number that is being typed and the timeline stay as they are.
    partial void OnFilterTextChanged(string value)
    {
        ListSelection.KeepWhile(() =>
        {
            ShowMatchingAnimations();

            _rebuildingList = true;
            SelectedAnim = Animations.FirstOrDefault(item => ReferenceEquals(item.Node, _editor.CurrentAnim));
            _rebuildingList = false;
        });

        UpdateStatusLabel();
    }

    /// <summary>Rebuilds the animation list after the animations changed and keeps the current animation, or selects another one when it is gone.</summary>
    private void RebuildAnimationsList()
    {
        ShowMatchingAnimations();

        if (_editor.Animations.Count == 0)
            SelectAnimation(null);
        else if (_editor.CurrentAnim is { } current && _editor.Animations.Contains(current))
            SelectedAnim = Animations.FirstOrDefault(item => ReferenceEquals(item.Node, current));
        else if (Animations.Count > 0)
            SelectedAnim = Animations.FirstOrDefault(item => item.Node.Index == _editor.CurrentAnim?.Index) ?? Animations[0];
        else if (_editor.CurrentAnim is not null)
        {
            // The filter hides every animation that is left, and the current one was deleted: an edit of it would come back over another one with the undo.
            FilterText = string.Empty;
            RebuildAnimationsList();
            return;
        }

        UpdateStatusLabel();
    }

    private void ShowMatchingAnimations()
    {
        var filter = AnimationListFilter.Parse(FilterText, _editor.Wad.GameVersion, _editor.Moveable.Id.TypeId);

        _rebuildingList = true;

        try
        {
            Animations.ReplaceAll(_editor.Animations.Where((node, index) => filter.IsMatch(index, node.WadAnimation)).Select(static node => new AnimListItem(node, GetAnimationLabel(node))));
        }
        finally
        {
            _rebuildingList = false;
        }
    }

    /// <summary>Allows the next parameter edit to push a fresh undo step.</summary>
    public void ResetUndoCoalescing() => _editor.MadeChanges = false;

    /// <summary>Refreshes the transform fields from the current keyframe, e.g. while a gizmo is being dragged.</summary>
    public void RefreshTransformUI() => UpdateTransformUI();

    private static string GetAnimationLabel(AnimationNode node) => "(" + node.Index + ") " + node.WadAnimation.Name;

    /// <summary>Handles an animation replaced by undo/redo: swaps the list item for the new node and optionally selects it.</summary>
    private void ReplaceAnimationItem(AnimationNode animation, bool focus)
    {
        var item = Animations.FirstOrDefault(entry => entry.Node.Index == animation.Index);

        // An undo step shows the animation that it changed.
        if (item is null && focus)
        {
            FilterText = string.Empty;
            item = Animations.FirstOrDefault(entry => entry.Node.Index == animation.Index);
        }

        if (item is null)
            return;

        var oldNode = item.Node;
        var cursorPosition = -1;

        if (_timeline is not null &&
            animation.DirectXAnimation.KeyFrames.Count == oldNode.DirectXAnimation.KeyFrames.Count &&
            animation.WadAnimation.FrameRate == oldNode.WadAnimation.FrameRate)
            cursorPosition = _timeline.Value;

        var newItem = new AnimListItem(animation, GetAnimationLabel(animation));
        var wasSelected = ReferenceEquals(item, SelectedAnim);
        var index = Animations.IndexOf(item);

        _rebuildingList = true;

        try
        {
            Animations[index] = newItem;

            if (wasSelected)
                SelectedAnim = newItem;
        }
        finally
        {
            _rebuildingList = false;
        }

        if (focus)
        {
            if (ReferenceEquals(SelectedAnim, newItem))
                SelectAnimation(animation);
            else
                SelectedAnim = newItem;

            if (_timeline is not null)
                _timeline.Value = cursorPosition != -1 ? cursorPosition : _timeline.Minimum;

            UpdateTransformUI();
        }

        SetSaved(false);
    }

    [RelayCommand]
    private void DeleteSelectedAnimations()
    {
        IReadOnlyList<AnimationNode> nodes = ListSelection.Shown;

        if (nodes.Count == 0)
            return;

        if (UserDialogs.Show(Owner, L("MsgConfirmDeleteSelected"), "Confirm", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == MessageBoxOutcome.No)
            return;

        for (int i = 0; i < nodes.Count; i++)
            DeleteAnimationCore(nodes[i], i == nodes.Count - 1);
    }
}
