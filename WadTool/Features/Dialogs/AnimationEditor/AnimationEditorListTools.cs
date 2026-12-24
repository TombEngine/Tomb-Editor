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
        _context.Panel?.Invalidate();
        _context.IsSaved = false;
        _context.TrackBar?.Invalidate();
    }

    [RelayCommand]
    private void AddAnimation()
    {
        var wadAnimation = new WadAnimation { FrameRate = 1, Name = "New Animation " + Editor.Animations.Count };
        var keyFrame = new WadKeyFrame();
        foreach (var bone in Editor.Moveable.Bones)
            keyFrame.Angles.Add(new WadKeyFrameRotation());
        wadAnimation.KeyFrames.Add(keyFrame);

        var dxAnimation = Animation.FromWad2(Editor.Moveable.Bones, wadAnimation);
        var node = new AnimationNode(wadAnimation, dxAnimation, Editor.Animations.Count);

        _edits.Add(node);

        _list.AddRow(node);
        _context.IsSaved = false;
        NameFocusRequested?.Invoke(this, EventArgs.Empty);
    }

    [RelayCommand]
    private void DeleteAnimation()
    {
        if (Editor.CurrentAnim is null) return;
        if (UserDialogs.Show(_context.Owner, "Do you really want to delete '" + Editor.CurrentAnim.WadAnimation.Name + "'?",
                "Confirm", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == MessageBoxOutcome.No)
            return;
        Delete([Editor.CurrentAnim]);
    }

    [RelayCommand]
    private void DeleteSelectedAnimations()
    {
        IReadOnlyList<AnimationNode> nodes = _list.Selection.Shown;

        if (nodes.Count == 0)
            return;

        if (UserDialogs.Show(_context.Owner, AnimationEditorContext.Localize("MsgConfirmDeleteSelected"), "Confirm", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == MessageBoxOutcome.No)
            return;

        Delete(nodes);
    }

    [RelayCommand]
    private void CutAnimation()
    {
        if (Editor.CurrentAnim is null) { _context.ShowPopup(AnimationEditorContext.Localize("MsgNoAnimationToCut"), PopupType.Warning); return; }

        // An undo can bring the deleted animation back, and an edit of it must not change what is pasted.
        _clipboard = Editor.CurrentAnim.Clone();
        DeleteAnimation();
    }

    [RelayCommand]
    private void CopyAnimation()
    {
        if (Editor.CurrentAnim is null) { _context.ShowPopup(AnimationEditorContext.Localize("MsgNoAnimationToCopy"), PopupType.Warning); return; }
        _clipboard = Editor.CurrentAnim.Clone();
    }

    [RelayCommand]
    private void PasteAnimation()
    {
        if (_clipboard is null || Editor.CurrentAnim is null) { _context.ShowPopup(AnimationEditorContext.Localize("MsgNoAnimationToPaste"), PopupType.Warning); return; }
        int animationIndex = Editor.Animations.Count;
        var pastedAnim = _clipboard.Clone(animationIndex);
        pastedAnim.WadAnimation.Name += " - Copy";

        _edits.Add(pastedAnim);
        _list.Rebuild();
        _list.Show(animationIndex);
        _context.IsSaved = false;
    }

    [RelayCommand]
    private void ReplaceAnimation()
    {
        if (_clipboard is null || Editor.CurrentAnim is null) { _context.ShowPopup(AnimationEditorContext.Localize("MsgNoAnimationToReplace"), PopupType.Warning); return; }
        Editor.UndoManager.PushAnimationChanged(Editor, Editor.CurrentAnim);
        int animationIndex = Editor.CurrentAnim.Index;
        var pastedAnim = _clipboard.Clone(animationIndex);
        Editor.Animations[animationIndex] = pastedAnim;
        pastedAnim.WadAnimation.Name += " - Copy";
        _list.Rebuild();
        _list.Show(animationIndex);
        _context.IsSaved = false;
    }

    [RelayCommand]
    private void SplitAnimation()
    {
        if (_context.TrackBar is not { } trackBar || Editor.CurrentAnim is null) { _context.ShowPopup(AnimationEditorContext.Localize("MsgNoAnimationToSplit"), PopupType.Warning); return; }

        if (Editor.CurrentAnim.DirectXAnimation.KeyFrames.Count < AnimationSplit.MinKeyFrames)
        { _context.ShowPopup(AnimationEditorContext.Localize("MsgSplitMinFrames"), PopupType.Error); return; }

        int numFrames = Editor.CurrentAnim.DirectXAnimation.KeyFrames.Count;
        if (trackBar.Value == 0 || trackBar.Value == numFrames - 1)
        { _context.ShowPopup(AnimationEditorContext.Localize("MsgSplitBadFrame"), PopupType.Error); return; }

        _edits.Split(Editor.CurrentAnim, trackBar.Value);

        _dialogs.ReloadStateChanges();
        _dialogs.ReloadAnimCommands();
        _list.Rebuild();
        _list.Show(Editor.Animations.Count - 1);
        _context.IsSaved = false;
    }
}
