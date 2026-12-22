#nullable enable

using CommunityToolkit.Mvvm.Input;
using Nickelony.Toolkit.MessageBox;
using System;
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

    private void OnKeyframesListChanged()
    {
        if (_timeline is null) return;
        if (_editor.ValidAnimationAndFrames)
        {
            _frameCount = _timeline.Value * _editor.CurrentAnim.WadAnimation.FrameRate;
            _timeline.Minimum = 0;
            _timeline.Maximum = _editor.CurrentAnim.DirectXAnimation.KeyFrames.Count - 1;
            bool previousAllowUpdate = _allowUpdate;
            _allowUpdate = false;
            EndFrame = _editor.CurrentAnim.WadAnimation.EndFrame;
            _allowUpdate = previousAllowUpdate;
            UpdateStatusLabel();
        }
        else
            StatusText = string.Empty;
    }

    private bool ValidAndSelected(bool prompt = true)
    {
        if (_timeline is null) return false;
        if (_timeline.SelectionIsEmpty)
        { if (prompt) ShowPopup(L("MsgNoFramesSelected"), PopupType.Error); }
        else if (_editor.CurrentAnim is null)
        { if (prompt) ShowPopup(L("MsgNoAnimationSelected"), PopupType.Error); }
        else if (_editor.CurrentAnim.DirectXAnimation.KeyFrames.Count == 0)
        { if (prompt) ShowPopup(L("MsgNoFrames"), PopupType.Error); }
        else
            return true;
        return false;
    }

    [RelayCommand(CanExecute = nameof(CanUndo))]
    private void Undo() => _editor.UndoManager.Undo();
    [RelayCommand(CanExecute = nameof(CanRedo))]
    private void Redo() => _editor.UndoManager.Redo();
    [RelayCommand(CanExecute = nameof(CanSave))]
    private void Save()
    {
        _editor.SaveChanges();
        SetSaved(true);
    }

    private void SetSaved(bool saved)
    {
        if (_isSaved == saved)
            return;

        _isSaved = saved;
        SaveCommand.NotifyCanExecuteChanged();
        Title = "Animation editor - " + _editor.Moveable.Id.ToString(_editor.Wad.GameVersion) + (saved ? "" : "*");
    }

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

        _editor.Animations.Add(node);
        var item = new AnimListItem(node, "(" + node.Index + ") " + node.WadAnimation.Name);
        Animations.Add(item);
        SelectedAnim = item;
        SetSaved(false);
        NameFocusRequested?.Invoke(this, EventArgs.Empty);
    }

    [RelayCommand]
    private void AddFrame()
    {
        if (_timeline is null) return;
        AddNewFrames(1, true);
    }

    // Inserts copies of the current keyframe after it, or keyframes in the rest pose when there is none.
    private void AddNewFrames(int count, bool undo)
    {
        if (_editor.CurrentAnim is null || _timeline is null) return;
        if (undo) _editor.UndoManager.PushAnimationChanged(_editor, _editor.CurrentAnim);

        var keyFrame = _editor.CurrentKeyFrame?.ToWad() ?? KeyFrameEdits.CreateRestPose(_editor.Moveable.Bones.Count);
        int index = Math.Min(_timeline.Value + 1, _editor.CurrentAnim.DirectXAnimation.KeyFrames.Count);

        _editor.CurrentAnim.EditKeyFrames(animation => KeyFrameEdits.Insert(animation, index, [.. Enumerable.Range(0, count).Select(_ => keyFrame.Clone())]));
        OnKeyframesListChanged();
    }

    [RelayCommand]
    private void DeleteFrame() => DeleteFrames(true);

    private void DeleteFrames(bool prompt)
    {
        if (_timeline is null || _panel is null || !ValidAndSelected(prompt)) return;

        if (prompt &&
            UserDialogs.Show(Owner, "Do you really want to delete frame" +
                (_timeline.SelectionSize == 1 ? " " + _timeline.Value : "s " + _timeline.Selection.X + "-" + _timeline.Selection.Y) + "?",
                "Confirm", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == MessageBoxOutcome.No)
            return;

        _editor.UndoManager.PushAnimationChanged(_editor, _editor.CurrentAnim);

        int selectionStart = _timeline.Selection.X;
        int selectionEnd = _timeline.Selection.Y;
        int cursorPos = (_timeline.Value < _timeline.Selection.X || _timeline.Value > _timeline.Selection.Y) ? _timeline.Value : -1;

        _editor.CurrentAnim.EditKeyFrames(animation => KeyFrameEdits.Delete(animation, selectionStart, selectionEnd));

        _timeline.ResetSelection();
        OnKeyframesListChanged();

        if (_editor.CurrentAnim.DirectXAnimation.KeyFrames.Count != 0)
            _timeline.Value = cursorPos != -1
                ? (cursorPos < selectionStart ? cursorPos : selectionStart + (cursorPos - selectionEnd - 1))
                : selectionStart;
        else
        {
            _timeline.Value = 0;
            StatusText = string.Empty;
        }
        _panel.Invalidate();
    }

    [RelayCommand]
    private void CutFrame()
    {
        if (!ValidAndSelected()) return;
        CopyFramesInternal(false);
        DeleteFrames(false);
    }

    [RelayCommand]
    private void CopyFrame() => CopyFramesInternal(true);

    private void CopyFramesInternal(bool updateGUI)
    {
        if (_timeline is null || !ValidAndSelected()) return;
        _editor.ClipboardKeyFrames.Clear();
        for (int i = _timeline.Selection.X; i <= _timeline.Selection.Y; i++)
            _editor.ClipboardKeyFrames.Add(_editor.CurrentAnim.DirectXAnimation.KeyFrames[i].Clone());
        if (updateGUI)
            _timeline.Highlight(_timeline.Selection.X, _timeline.Selection.Y);
    }

    [RelayCommand]
    private void PasteFrame()
    {
        if (_timeline is null || _panel is null || _editor.CurrentAnim is null) return;
        if (_editor.ClipboardKeyFrames is null || _editor.ClipboardKeyFrames.Count <= 0)
        {
            ShowPopup(L("MsgNothingToPaste"), PopupType.Warning);
            return;
        }

        _editor.UndoManager.PushAnimationChanged(_editor, _editor.CurrentAnim);

        int startIndex = _timeline.SelectionIsEmpty ? _timeline.Value : _timeline.Selection.X;
        int endIndex = _timeline.SelectionIsEmpty ? _timeline.Value : _timeline.Selection.Y;
        int cursorPos = (_timeline.SelectionIsEmpty || _timeline.Value < _timeline.Selection.X || _timeline.Value > _timeline.Selection.Y) ? _timeline.Value : -1;

        WadKeyFrame[] pasted = [.. _editor.ClipboardKeyFrames.Select(static keyFrame => keyFrame.ToWad())];

        _editor.CurrentAnim.EditKeyFrames(_timeline.SelectionIsEmpty
            ? animation => KeyFrameEdits.Insert(animation, startIndex, pasted)
            : animation => KeyFrameEdits.Replace(animation, startIndex, endIndex, pasted));
        OnKeyframesListChanged();

        int insertEnd = startIndex + _editor.ClipboardKeyFrames.Count - 1;
        if (cursorPos != -1 && cursorPos <= _timeline.Maximum)
            _timeline.Value = cursorPos < startIndex ? cursorPos : insertEnd + (cursorPos - endIndex) + (_timeline.SelectionIsEmpty ? 1 : 0);
        else
            _timeline.Value = insertEnd;

        _timeline.ResetSelection();
        _timeline.Highlight(startIndex, insertEnd);
        _panel.Invalidate();
    }

    [RelayCommand]
    private void EditAnimCommands() => EditAnimCommands(null);

    /// <summary>Opens the anim commands editor, optionally selecting the given command.</summary>
    public void EditAnimCommands(WadAnimCommand? command)
    {
        if (_editor.CurrentAnim is null) return;

        // The window is modeless and follows the current animation live, so reuse an open one.
        if (_toolWindows.Find<AnimCommandsEditorWindowViewModel>() is { } open && _toolWindows.Activate(open))
        {
            open.SelectCommandOrAdd(command);
            return;
        }

        var vm = new AnimCommandsEditorWindowViewModel(_editor, _editor.CurrentAnim, command);
        _toolWindows.Show(vm, Owner);
    }

    [RelayCommand]
    private void EditStateChanges() => EditStateChanges(null);

    private void EditStateChanges(WadStateChange? newStateChange)
    {
        if (_editor.CurrentAnim is null) return;

        if (_toolWindows.Find<StateChangesEditorWindowViewModel>() is { } open && _toolWindows.Activate(open))
            return;

        var vm = new StateChangesEditorWindowViewModel(_editor, _editor.CurrentAnim, newStateChange);
        _toolWindows.Show(vm, Owner);
    }

    // The windows of the state changes and the commands hold copies, which they would write back over what the editor changed itself.
    private void ReloadStateChangesWindow() => _toolWindows.Find<StateChangesEditorWindowViewModel>()?.Reload();

    private void ReloadAnimCommandsWindow() => _toolWindows.Find<AnimCommandsEditorWindowViewModel>()?.Reload();

    [RelayCommand]
    private void FixAnimation() => FixAnimations(AnimationFixScope.Current);

    // ---- Animation operations ----

    [RelayCommand]
    private void DeleteAnimation()
    {
        if (_editor.CurrentAnim is null) return;
        if (UserDialogs.Show(Owner, "Do you really want to delete '" + _editor.CurrentAnim.WadAnimation.Name + "'?",
                "Confirm", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == MessageBoxOutcome.No)
            return;
        DeleteAnimationCore(_editor.CurrentAnim);
    }

    internal void DeleteAnimationCore(AnimationNode animToDelete, bool updateUi = true)
    {
        if (animToDelete is null || !_editor.Animations.Contains(animToDelete)) return;

        int currentIndex = _editor.Animations.IndexOf(animToDelete);
        for (int i = 0; i < _editor.Animations.Count; i++)
        {
            if (i == currentIndex) continue;
            var animation = _editor.Animations[i];
            if (animation.Index > currentIndex) animation.Index--;
            if (animation.WadAnimation.NextAnimation > currentIndex) animation.WadAnimation.NextAnimation--;
            foreach (var stateChange in animation.WadAnimation.StateChanges)
                foreach (var dispatch in stateChange.Dispatches)
                    if (dispatch.NextAnimation > currentIndex) dispatch.NextAnimation--;
        }

        _editor.Animations.Remove(animToDelete);

        // An undo step puts an animation back by its index, which means another animation now.
        _editor.UndoManager.ClearAll();
        _editor.MadeChanges = false;

        if (!updateUi)
            return;

        ReloadStateChangesWindow();
        RebuildAnimationsList();
        _panel?.Invalidate();
        SetSaved(false);
        _timeline?.Invalidate();
    }

    [RelayCommand]
    private void CutAnimation()
    {
        if (_editor.CurrentAnim is null) { ShowPopup(L("MsgNoAnimationToCut"), PopupType.Warning); return; }
        _editor.ClipboardNode = _editor.CurrentAnim;
        DeleteAnimation();
    }

    [RelayCommand]
    private void CopyAnimation()
    {
        if (_editor.CurrentAnim is null) { ShowPopup(L("MsgNoAnimationToCopy"), PopupType.Warning); return; }
        _editor.ClipboardNode = _editor.CurrentAnim.Clone();
    }

    [RelayCommand]
    private void PasteAnimation()
    {
        if (_editor.ClipboardNode is null || _editor.CurrentAnim is null) { ShowPopup(L("MsgNoAnimationToPaste"), PopupType.Warning); return; }
        int animationIndex = _editor.Animations.Count;
        var pastedAnim = _editor.ClipboardNode.Clone(animationIndex);
        _editor.Animations.Add(pastedAnim);
        pastedAnim.WadAnimation.Name += " - Copy";
        RebuildAnimationsList();
        SelectAnimByIndex(animationIndex);
        SetSaved(false);
    }

    [RelayCommand]
    private void ReplaceAnimation()
    {
        if (_editor.ClipboardNode is null || _editor.CurrentAnim is null) { ShowPopup(L("MsgNoAnimationToReplace"), PopupType.Warning); return; }
        _editor.UndoManager.PushAnimationChanged(_editor, _editor.CurrentAnim);
        int animationIndex = _editor.CurrentAnim.Index;
        var pastedAnim = _editor.ClipboardNode.Clone(animationIndex);
        _editor.Animations[animationIndex] = pastedAnim;
        pastedAnim.WadAnimation.Name += " - Copy";
        RebuildAnimationsList();
        SelectAnimByIndex(animationIndex);
        SetSaved(false);
    }

    [RelayCommand]
    private void SplitAnimation()
    {
        if (_timeline is null || _editor.CurrentAnim is null) { ShowPopup(L("MsgNoAnimationToSplit"), PopupType.Warning); return; }

        if (_editor.CurrentAnim.DirectXAnimation.KeyFrames.Count < AnimationSplit.MinKeyFrames)
        { ShowPopup(L("MsgSplitMinFrames"), PopupType.Error); return; }

        int numFrames = _editor.CurrentAnim.DirectXAnimation.KeyFrames.Count;
        if (_timeline.Value == 0 || _timeline.Value == numFrames - 1)
        { ShowPopup(L("MsgSplitBadFrame"), PopupType.Error); return; }

        var node = _editor.CurrentAnim;
        int secondIndex = _editor.Animations.Count;
        int keyFrame = _timeline.Value;
        int cut = AnimationSplit.GetCut(node.WadAnimation, keyFrame);
        node.StoreKeyFrames();
        var second = node.WadAnimation.Clone();
        second.Name += AnimationSplit.SecondNameSuffix;

        node.EditKeyFrames(animation => AnimationSplit.Divide(animation, keyFrame, second));
        _editor.Animations.Add(new AnimationNode(second, Animation.FromWad2(_editor.Moveable.Bones, second), secondIndex));

        foreach (var animation in _editor.Animations)
            _ = AnimationSplit.MoveLinks(animation.WadAnimation, node.Index, secondIndex, cut);

        ReloadStateChangesWindow();
        ReloadAnimCommandsWindow();
        RebuildAnimationsList();
        SelectAnimByIndex(_editor.Animations.Count - 1);
        SetSaved(false);
    }
}
