#nullable enable

using CommunityToolkit.Mvvm.Input;
using Nickelony.Toolkit.MessageBox;
using System;
using System.Collections.Generic;
using System.Linq;
using TombLib;
using TombLib.Graphics;
using TombLib.Utils;
using TombLib.Wad;
using TombLib.Wad.AnimationEditing;
using TombLib.WPF;
using TombLib.WPF.CustomControls;
using TombLib.WPF.Dialogs;

namespace WadTool.Features.Dialogs.AnimEditor;

/// <summary>The tools that change the key frames of the current animation, with the key frames that were cut or copied.</summary>
public sealed partial class AnimationEditorFrameTools
{
    private readonly AnimationEditorContext _context;
    private readonly AnimationEditorTimeline _timeline;
    private readonly AnimationEditorList _list;
    private readonly AnimationEditorDialogs _dialogs;
    private readonly List<KeyFrame> _clipboard = [];

    /// <summary>Initializes the key frame tools of an editor.</summary>
    /// <param name="context">What the parts of the editor share.</param>
    /// <param name="timeline">The timeline of the current animation.</param>
    /// <param name="list">The list, which shows an animation again whose frames are all new.</param>
    /// <param name="dialogs">The windows, of which one shows the commands that move with the frames.</param>
    internal AnimationEditorFrameTools(AnimationEditorContext context, AnimationEditorTimeline timeline, AnimationEditorList list, AnimationEditorDialogs dialogs)
    {
        _context = context;
        _timeline = timeline;
        _list = list;
        _dialogs = dialogs;
    }

    private AnimationEditor Editor => _context.Editor;

    [RelayCommand]
    private void AddFrame()
    {
        if (_context.TrackBar is not { } trackBar) return;
        AddNewFrames(1);
    }

    [RelayCommand]
    private void InsertFramesAfterCurrent()
    {
        if (_context.TrackBar is not { } trackBar || Editor.CurrentAnim is null)
            return;

        var input = InputBox.Show(_context.Owner, "Add frames", "How many frames to add?", "1");

        if (input is null)
            return;

        if (!int.TryParse(input, out int framesCount) || framesCount <= 0)
        {
            _context.ShowPopup(AnimationEditorContext.Localize("MsgNumberGreaterThanOne"), PopupType.Error);
            return;
        }

        AddNewFrames(framesCount);
    }

    // Inserts copies of the current keyframe after it, or keyframes in the rest pose when there is none.
    private void AddNewFrames(int count)
    {
        if (Editor.CurrentAnim is null || _context.TrackBar is not { } trackBar) return;
        Editor.UndoManager.PushAnimationChanged(Editor, Editor.CurrentAnim);

        var keyFrame = Editor.CurrentKeyFrame?.ToWad() ?? KeyFrameEdits.CreateRestPose(Editor.Moveable.Bones.Count);
        int index = Math.Min(trackBar.Value + 1, Editor.CurrentAnim.DirectXAnimation.KeyFrames.Count);

        Editor.CurrentAnim.EditKeyFrames(animation => KeyFrameEdits.Insert(animation, index, [.. Enumerable.Range(0, count).Select(_ => keyFrame.Clone())]));
        _timeline.ReadKeyFrames();
    }

    [RelayCommand]
    private void DeleteFrame() => DeleteFrames(true);

    private void DeleteFrames(bool prompt)
    {
        if (_context.TrackBar is not { } trackBar || _context.Panel is not { } panel || !ValidAndSelected(prompt)) return;

        if (prompt &&
            UserDialogs.Show(_context.Owner, "Do you really want to delete frame" +
                (trackBar.SelectionSize == 1 ? " " + trackBar.Value : "s " + trackBar.Selection.X + "-" + trackBar.Selection.Y) + "?",
                "Confirm", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == MessageBoxOutcome.No)
            return;

        Editor.UndoManager.PushAnimationChanged(Editor, Editor.CurrentAnim);

        int selectionStart = trackBar.Selection.X;
        int selectionEnd = trackBar.Selection.Y;
        int cursorPos = (trackBar.Value < trackBar.Selection.X || trackBar.Value > trackBar.Selection.Y) ? trackBar.Value : -1;

        Editor.CurrentAnim.EditKeyFrames(animation => KeyFrameEdits.Delete(animation, selectionStart, selectionEnd));

        trackBar.ResetSelection();
        _timeline.ReadKeyFrames();

        if (Editor.CurrentAnim.DirectXAnimation.KeyFrames.Count != 0)
            trackBar.Value = cursorPos != -1
                ? (cursorPos < selectionStart ? cursorPos : selectionStart + (cursorPos - selectionEnd - 1))
                : selectionStart;
        else
        {
            trackBar.Value = 0;
            _timeline.StatusText = string.Empty;
        }
        panel.Invalidate();
    }

    [RelayCommand]
    private void DeleteEveryNthFrame()
    {
        if (_context.TrackBar is not { } trackBar || Editor.CurrentAnim is null)
            return;

        var input = InputBox.Show(_context.Owner, "Delete every nth frame", "Enter number", "2");

        if (input is null)
            return;

        if (!int.TryParse(input, out int step) || step <= 1)
        {
            _context.ShowPopup(AnimationEditorContext.Localize("MsgNumberGreaterThanOne"), PopupType.Error);
            return;
        }

        Editor.UndoManager.PushAnimationChanged(Editor, Editor.CurrentAnim);
        Editor.CurrentAnim.EditKeyFrames(animation => KeyFrameEdits.DeleteEveryNth(animation, step));

        _context.IsSaved = false;
        RefreshAfterResample();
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
        if (_context.TrackBar is not { } trackBar || !ValidAndSelected()) return;
        _clipboard.Clear();
        for (int i = trackBar.Selection.X; i <= trackBar.Selection.Y; i++)
            _clipboard.Add(Editor.CurrentAnim.DirectXAnimation.KeyFrames[i].Clone());
        if (updateGUI)
            trackBar.Highlight(trackBar.Selection.X, trackBar.Selection.Y);
    }

    [RelayCommand]
    private void PasteFrame()
    {
        if (_context.TrackBar is not { } trackBar || _context.Panel is not { } panel || Editor.CurrentAnim is null) return;
        if (_clipboard.Count <= 0)
        {
            _context.ShowPopup(AnimationEditorContext.Localize("MsgNothingToPaste"), PopupType.Warning);
            return;
        }

        Editor.UndoManager.PushAnimationChanged(Editor, Editor.CurrentAnim);

        int startIndex = trackBar.SelectionIsEmpty ? trackBar.Value : trackBar.Selection.X;
        int endIndex = trackBar.SelectionIsEmpty ? trackBar.Value : trackBar.Selection.Y;
        int cursorPos = (trackBar.SelectionIsEmpty || trackBar.Value < trackBar.Selection.X || trackBar.Value > trackBar.Selection.Y) ? trackBar.Value : -1;

        WadKeyFrame[] pasted = [.. _clipboard.Select(static keyFrame => keyFrame.ToWad())];

        Editor.CurrentAnim.EditKeyFrames(trackBar.SelectionIsEmpty
            ? animation => KeyFrameEdits.Insert(animation, startIndex, pasted)
            : animation => KeyFrameEdits.Replace(animation, startIndex, endIndex, pasted));
        _timeline.ReadKeyFrames();

        int insertEnd = startIndex + _clipboard.Count - 1;
        if (cursorPos != -1 && cursorPos <= trackBar.Maximum)
            trackBar.Value = cursorPos < startIndex ? cursorPos : insertEnd + (cursorPos - endIndex) + (trackBar.SelectionIsEmpty ? 1 : 0);
        else
            trackBar.Value = insertEnd;

        trackBar.ResetSelection();
        trackBar.Highlight(startIndex, insertEnd);
        panel.Invalidate();
    }

    [RelayCommand]
    private void Interpolate()
    {
        if (_context.TrackBar is not { } trackBar || !ValidAndSelected()) return;

        int numFrames;
        var selection = MathC.Clamp(trackBar.Selection.Y - trackBar.Selection.X - 1, 0, int.MaxValue).ToString();
        string? input = InputBox.Show(_context.Owner, "Interpolation", "Enter number of interpolated frames:", selection);
        if (input is null) return;
        if (!int.TryParse(input, out numFrames)) numFrames = 3;

        Editor.UndoManager.PushAnimationChanged(Editor, Editor.CurrentAnim);
        int start = trackBar.Selection.X;
        int end = (trackBar.SelectionSize == 1 && trackBar.Selection.Y == trackBar.Maximum) ? trackBar.Minimum : trackBar.Selection.Y;
        InterpolateFrames(start, end, Math.Max(numFrames, 0));
    }

    private void InterpolateFrames(int frameIndex1, int frameIndex2, int numFrames)
    {
        if (_context.TrackBar is not { } trackBar || _context.Panel is not { } panel) return;

        Editor.CurrentAnim.EditKeyFrames(animation => KeyFrameEdits.Interpolate(animation, frameIndex1, frameIndex2, numFrames));

        _timeline.ReadKeyFrames();
        trackBar.Highlight(frameIndex1, frameIndex1 + numFrames + 1);
        trackBar.ResetSelection();
        trackBar.Value = frameIndex1 + numFrames + 1;
        _context.ShowPopup(AnimationEditorContext.Localize("MsgInterpolated", numFrames, frameIndex1, frameIndex2), PopupType.Info);
    }

    [RelayCommand]
    private void Reverse()
    {
        if (_context.TrackBar is not { } trackBar || _context.Panel is not { } panel || !Editor.ValidAnimationAndFrames) return;
        Editor.UndoManager.PushAnimationChanged(Editor, Editor.CurrentAnim);

        int start = 0, end = Editor.CurrentAnim.DirectXAnimation.KeyFrames.Count - 1;
        if (!Editor.SelectionIsEmpty) { start = Editor.Selection.X; end = Editor.Selection.Y; }

        Editor.CurrentAnim.EditKeyFrames(animation => AnimationFrameLinks.MoveCommands(animation, KeyFrameEdits.Reverse(animation, start, end)));
        _dialogs.ReloadAnimCommands();

        trackBar.Highlight(start, end);
        _timeline.SelectFrame();
    }

    [RelayCommand]
    private void Mirror()
    {
        if (_context.TrackBar is not { } trackBar || _context.Panel is not { } panel || !Editor.ValidAnimationAndFrames) return;

        int start = 0, end = Editor.CurrentAnim.DirectXAnimation.KeyFrames.Count - 1;
        if (!Editor.SelectionIsEmpty) { start = Editor.Selection.X; end = Editor.Selection.Y; }

        Editor.CurrentAnim.StoreKeyFrames();
        bool flipZ = KeyFrameEdits.MirrorFlipsDepth(Editor.CurrentAnim.WadAnimation.KeyFrames);

        var bonePairs = panel.Model.GetBonePairs(flipZ);
        if (bonePairs is null || bonePairs.Count == 0) { _context.ShowPopup(AnimationEditorContext.Localize("MsgNoBonesMirror"), PopupType.Error); return; }
        if (flipZ) _context.ShowPopup(AnimationEditorContext.Localize("MsgBrokenIdentityRotation"), PopupType.Warning);

        Editor.UndoManager.PushAnimationChanged(Editor, Editor.CurrentAnim);

        Editor.CurrentAnim.EditKeyFrames(animation => KeyFrameEdits.Mirror(animation, bonePairs, start, end));

        // HACK: bounce undo so bounding box and translation update correctly.
        Editor.UndoManager.Undo();
        Editor.UndoManager.Redo();

        if (!flipZ && Editor.Moveable.Id.TypeId != 0 && Editor.Moveable.Meshes.Count > 3)
            _context.ShowPopup("Animation mirroring may fail on certain non-Lara models.\nPlease check animation integrity.", PopupType.Info);

        trackBar.Highlight(start, end);
        _timeline.SelectFrame();
    }

    [RelayCommand]
    private void ResampleAnimation()
    {
        if (Editor.CurrentAnim is null)
            return;

        var input = InputBox.Show(_context.Owner, "Resample animation", "Enter resample multiplier (speed)", "2");

        if (input is null)
            return;

        if (!int.TryParse(input, out int multiplier) || multiplier <= 1)
        {
            _context.ShowPopup(AnimationEditorContext.Localize("MsgNumberGreaterThanOne"), PopupType.Error);
            return;
        }

        Editor.UndoManager.PushAnimationChanged(Editor, Editor.CurrentAnim);
        Editor.CurrentAnim.EditKeyFrames(animation => AnimationFrameLinks.MoveCommands(animation, KeyFrameEdits.Resample(animation, multiplier)));
        _dialogs.ReloadAnimCommands();
        RefreshAfterResample();
    }

    [RelayCommand]
    private void ResampleAnimationToFramerate()
    {
        if (Editor.CurrentAnim is null)
            return;

        if (Editor.CurrentAnim.WadAnimation.FrameRate < 2)
        {
            _context.ShowPopup(AnimationEditorContext.Localize("MsgAlreadyFramerateOne"), PopupType.Error);
            return;
        }

        Editor.UndoManager.PushAnimationChanged(Editor, Editor.CurrentAnim);
        Editor.CurrentAnim.EditKeyFrames(static animation => KeyFrameEdits.ResampleToGameFrames(animation));
        RefreshAfterResample();
    }

    private void RefreshAfterResample()
    {
        if (_context.TrackBar is not { } trackBar || Editor.CurrentAnim is null)
            return;

        _context.IsSaved = false;
        _list.Show(Editor.CurrentAnim);
        trackBar.Highlight();
    }

    private bool ValidAndSelected(bool prompt = true)
    {
        if (_context.TrackBar is not { } trackBar) return false;
        if (trackBar.SelectionIsEmpty)
        { if (prompt) _context.ShowPopup(AnimationEditorContext.Localize("MsgNoFramesSelected"), PopupType.Error); }
        else if (Editor.CurrentAnim is null)
        { if (prompt) _context.ShowPopup(AnimationEditorContext.Localize("MsgNoAnimationSelected"), PopupType.Error); }
        else if (Editor.CurrentAnim.DirectXAnimation.KeyFrames.Count == 0)
        { if (prompt) _context.ShowPopup(AnimationEditorContext.Localize("MsgNoFrames"), PopupType.Error); }
        else
            return true;
        return false;
    }
}
