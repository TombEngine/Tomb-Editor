#nullable enable

using CommunityToolkit.Mvvm.Input;
using Nickelony.Toolkit.MessageBox;
using System;
using System.Collections.Generic;
using System.Linq;
using TombLib.Graphics;
using TombLib.Utils;
using TombLib.WPF.Dialogs;
using TombLib.Wad;
using TombLib.Wad.AnimationEditing;
using TombLib.WPF;
using WadTool.Features.Dialogs.AnimCommandsEditor;
using WadTool.Features.Dialogs.StateChangesEditor;

namespace WadTool.Features.Dialogs.AnimEditor;

/// <summary>Keyframe and animation editing operations.</summary>
public partial class AnimationEditorWindowViewModel
{
    // ---- Keyframe & animation operations ----

    [RelayCommand(CanExecute = nameof(CanUndo))]
    private void Undo() => _editor.UndoManager.Undo();
    [RelayCommand(CanExecute = nameof(CanRedo))]
    private void Redo() => _editor.UndoManager.Redo();
    [RelayCommand(CanExecute = nameof(CanSave))]
    private void Save()
    {
        _editor.SaveChanges();
        _context.IsSaved = true;
    }

    private void OnSavedChanged()
    {
        SaveCommand.NotifyCanExecuteChanged();
        ShowTitle();
    }

    private void ShowTitle()
        => Title = "Animation editor - " + _editor.Moveable.Id.ToString(_editor.Wad.GameVersion) + (_context.IsSaved ? "" : "*");

    [RelayCommand]
    private void AddAnimation()
    {
        var wadAnimation = new WadAnimation { FrameRate = 1, Name = "New Animation " + _editor.Animations.Count };
        var keyFrame = new WadKeyFrame();
        foreach (var bone in _editor.Moveable.Bones)
            keyFrame.Angles.Add(new WadKeyFrameRotation());
        wadAnimation.KeyFrames.Add(keyFrame);

        var dxAnimation = Animation.FromWad2(_editor.Moveable.Bones, wadAnimation);
        var node = new AnimationNode(wadAnimation, dxAnimation, _editor.Animations.Count);

        _listEdits.Add(node);

        AnimationList.AddRow(node);
        _context.IsSaved = false;
        NameFocusRequested?.Invoke(this, EventArgs.Empty);
    }

    // ---- Animation operations ----

    [RelayCommand]
    private void DeleteAnimation()
    {
        if (_editor.CurrentAnim is null) return;
        if (UserDialogs.Show(_context.Owner, "Do you really want to delete '" + _editor.CurrentAnim.WadAnimation.Name + "'?",
                "Confirm", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == MessageBoxOutcome.No)
            return;
        DeleteAnimations([_editor.CurrentAnim]);
    }

    /// <summary>Deletes animations as one undo step.</summary>
    /// <param name="animations">The animations.</param>
    internal void DeleteAnimations(IReadOnlyList<AnimationNode> animations)
    {
        if (!_listEdits.Delete(animations))
            return;

        Dialogs.ReloadStateChanges();
        AnimationList.Rebuild();
        _panel?.Invalidate();
        _context.IsSaved = false;
        _timeline?.Invalidate();
    }

    [RelayCommand]
    private void DeleteSelectedAnimations()
    {
        IReadOnlyList<AnimationNode> nodes = AnimationList.Selection.Shown;

        if (nodes.Count == 0)
            return;

        if (UserDialogs.Show(_context.Owner, AnimationEditorContext.Localize("MsgConfirmDeleteSelected"), "Confirm", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == MessageBoxOutcome.No)
            return;

        DeleteAnimations(nodes);
    }

    [RelayCommand]
    private void CutAnimation()
    {
        if (_editor.CurrentAnim is null) { _context.ShowPopup(AnimationEditorContext.Localize("MsgNoAnimationToCut"), PopupType.Warning); return; }

        // An undo can bring the deleted animation back, and an edit of it must not change what is pasted.
        _editor.ClipboardNode = _editor.CurrentAnim.Clone();
        DeleteAnimation();
    }

    [RelayCommand]
    private void CopyAnimation()
    {
        if (_editor.CurrentAnim is null) { _context.ShowPopup(AnimationEditorContext.Localize("MsgNoAnimationToCopy"), PopupType.Warning); return; }
        _editor.ClipboardNode = _editor.CurrentAnim.Clone();
    }

    [RelayCommand]
    private void PasteAnimation()
    {
        if (_editor.ClipboardNode is null || _editor.CurrentAnim is null) { _context.ShowPopup(AnimationEditorContext.Localize("MsgNoAnimationToPaste"), PopupType.Warning); return; }
        int animationIndex = _editor.Animations.Count;
        var pastedAnim = _editor.ClipboardNode.Clone(animationIndex);
        pastedAnim.WadAnimation.Name += " - Copy";

        _listEdits.Add(pastedAnim);
        AnimationList.Rebuild();
        AnimationList.Show(animationIndex);
        _context.IsSaved = false;
    }

    [RelayCommand]
    private void ReplaceAnimation()
    {
        if (_editor.ClipboardNode is null || _editor.CurrentAnim is null) { _context.ShowPopup(AnimationEditorContext.Localize("MsgNoAnimationToReplace"), PopupType.Warning); return; }
        _editor.UndoManager.PushAnimationChanged(_editor, _editor.CurrentAnim);
        int animationIndex = _editor.CurrentAnim.Index;
        var pastedAnim = _editor.ClipboardNode.Clone(animationIndex);
        _editor.Animations[animationIndex] = pastedAnim;
        pastedAnim.WadAnimation.Name += " - Copy";
        AnimationList.Rebuild();
        AnimationList.Show(animationIndex);
        _context.IsSaved = false;
    }

    [RelayCommand]
    private void SplitAnimation()
    {
        if (_timeline is null || _editor.CurrentAnim is null) { _context.ShowPopup(AnimationEditorContext.Localize("MsgNoAnimationToSplit"), PopupType.Warning); return; }

        if (_editor.CurrentAnim.DirectXAnimation.KeyFrames.Count < AnimationSplit.MinKeyFrames)
        { _context.ShowPopup(AnimationEditorContext.Localize("MsgSplitMinFrames"), PopupType.Error); return; }

        int numFrames = _editor.CurrentAnim.DirectXAnimation.KeyFrames.Count;
        if (_timeline.Value == 0 || _timeline.Value == numFrames - 1)
        { _context.ShowPopup(AnimationEditorContext.Localize("MsgSplitBadFrame"), PopupType.Error); return; }

        _listEdits.Split(_editor.CurrentAnim, _timeline.Value);

        Dialogs.ReloadStateChanges();
        Dialogs.ReloadAnimCommands();
        AnimationList.Rebuild();
        AnimationList.Show(_editor.Animations.Count - 1);
        _context.IsSaved = false;
    }
}
