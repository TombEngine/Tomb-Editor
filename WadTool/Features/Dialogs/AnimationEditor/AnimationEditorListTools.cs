#nullable enable

using CommunityToolkit.Mvvm.Input;
using Nickelony.Toolkit.MessageBox;
using System;
using System.Collections.Generic;
using TombLib.Graphics;
using TombLib.Utils;
using TombLib.Wad;
using TombLib.Wad.AnimationEditing;
using TombLib.WPF;

namespace WadTool.Features.Dialogs.AnimEditor;

/// <summary>The tools that change the list of animations, with the animation that was cut or copied.</summary>
public sealed partial class AnimationEditorListTools
{
    private readonly AnimationEditorContext _context;
    private readonly AnimationEditorList _list;
    private readonly AnimationListEdits _edits;
    private readonly AnimationEditorDialogs _dialogs;

    private AnimationNode? _clipboard;

    /// <summary>Initializes the animation tools of an editor.</summary>
    /// <param name="context">What the parts of the editor share.</param>
    /// <param name="list">The animation list.</param>
    /// <param name="edits">The changes of the animations.</param>
    /// <param name="dialogs">The windows that show copies of what the tools change.</param>
    internal AnimationEditorListTools(AnimationEditorContext context, AnimationEditorList list, AnimationListEdits edits, AnimationEditorDialogs dialogs)
    {
        _context = context;
        _list = list;
        _edits = edits;
        _dialogs = dialogs;
    }

    /// <summary>Raised when the animation name field should receive keyboard focus, e.g. after adding a new animation.</summary>
    public event EventHandler? NameFocusRequested;

    private AnimationEditor Editor => _context.Editor;

    /// <summary>Deletes animations as one undo step.</summary>
    /// <param name="animations">The animations.</param>
    internal void Delete(IReadOnlyList<AnimationNode> animations)
    {
        if (!_edits.Delete(animations))
            return;

        _dialogs.ReloadStateChanges();
        _list.Rebuild();
        _context.IsSaved = false;
        _context.Redraw();
    }

    [RelayCommand]
    private void AddAnimation()
    {
        int index = Editor.Animations.Count;
        var animation = new WadAnimation { FrameRate = 1, Name = "New Animation " + index };

        animation.KeyFrames.Add(KeyFrameEdits.CreateRestPose(Editor.Moveable.Bones.Count));

        var node = new AnimationNode(animation, Animation.FromWad2(Editor.Moveable.Bones, animation), index);

        _edits.Add(node);
        _list.AddRow(node);
        _context.IsSaved = false;
        NameFocusRequested?.Invoke(this, EventArgs.Empty);
    }

    [RelayCommand]
    private void DeleteAnimation()
    {
        if (Editor.CurrentAnim is not null && Confirm("Do you really want to delete '" + Editor.CurrentAnim.WadAnimation.Name + "'?"))
            Delete([Editor.CurrentAnim]);
    }

    [RelayCommand]
    private void DeleteSelectedAnimations()
    {
        List<AnimationNode> selected = _list.Selection.Shown;

        if (selected.Count > 0 && Confirm(AnimationEditorContext.Localize("MsgConfirmDeleteSelected")))
            Delete(selected);
    }

    [RelayCommand]
    private void CutAnimation()
    {
        if (Editor.CurrentAnim is null)
        {
            Warn("MsgNoAnimationToCut");
            return;
        }

        // An undo can bring the deleted animation back, and an edit of it must not change what is pasted.
        _clipboard = Editor.CurrentAnim.Clone();
        DeleteAnimation();
    }

    [RelayCommand]
    private void CopyAnimation()
    {
        if (Editor.CurrentAnim is null)
            Warn("MsgNoAnimationToCopy");
        else
            _clipboard = Editor.CurrentAnim.Clone();
    }

    [RelayCommand]
    private void PasteAnimation()
    {
        if (_clipboard is null || Editor.CurrentAnim is null)
        {
            Warn("MsgNoAnimationToPaste");
            return;
        }

        AnimationNode pasted = CreatePasted(_clipboard, Editor.Animations.Count);

        _edits.Add(pasted);
        ShowChanged(pasted.Index);
    }

    [RelayCommand]
    private void ReplaceAnimation()
    {
        if (_clipboard is null || Editor.CurrentAnim is null)
        {
            Warn("MsgNoAnimationToReplace");
            return;
        }

        Editor.UndoManager.PushAnimationChanged(Editor, Editor.CurrentAnim);

        int index = Editor.CurrentAnim.Index;

        Editor.Animations[index] = CreatePasted(_clipboard, index);
        ShowChanged(index);
    }

    [RelayCommand]
    private void SplitAnimation()
    {
        if (_context.TrackBar is not { } trackBar || Editor.CurrentAnim is null)
        {
            Warn("MsgNoAnimationToSplit");
            return;
        }

        int count = Editor.CurrentAnim.DirectXAnimation.KeyFrames.Count;

        if (count < AnimationSplit.MinKeyFrames)
        {
            _context.ShowPopup(AnimationEditorContext.Localize("MsgSplitMinFrames"), PopupType.Error);
            return;
        }

        if (trackBar.Value == 0 || trackBar.Value == count - 1)
        {
            _context.ShowPopup(AnimationEditorContext.Localize("MsgSplitBadFrame"), PopupType.Error);
            return;
        }

        _edits.Split(Editor.CurrentAnim, trackBar.Value);
        _dialogs.ReloadStateChanges();
        _dialogs.ReloadAnimCommands();
        ShowChanged(Editor.Animations.Count - 1);
    }

    private static AnimationNode CreatePasted(AnimationNode copied, int index)
    {
        AnimationNode pasted = copied.Clone(index);

        pasted.WadAnimation.Name += " - Copy";

        return pasted;
    }

    private void ShowChanged(int index)
    {
        _list.Rebuild();
        _list.Show(index);
        _context.IsSaved = false;
    }

    private bool Confirm(string question)
        => UserDialogs.Show(_context.Owner, question, "Confirm", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != MessageBoxOutcome.No;

    private void Warn(string text)
        => _context.ShowPopup(AnimationEditorContext.Localize(text), PopupType.Warning);
}
