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
    private void AddFrame() => AddFrames(1);

    [RelayCommand]
    private void InsertFramesAfterCurrent()
    {
        if (_context.TrackBar is null || Editor.CurrentAnim is null)
            return;

        if (AskForNumber("Add frames", "How many frames to add?", "1", minimum: 1) is { } count)
            AddFrames(count);
    }

    // Inserts copies of the current keyframe after it, or keyframes in the rest pose when there is none.
    private void AddFrames(int count)
    {
        if (Editor.CurrentAnim is null || _context.TrackBar is not { } trackBar)
            return;

        Editor.UndoManager.PushAnimationChanged(Editor, Editor.CurrentAnim);

        WadKeyFrame keyFrame = Editor.CurrentKeyFrame?.ToWad() ?? KeyFrameEdits.CreateRestPose(Editor.Moveable.Bones.Count);
        int index = Math.Min(trackBar.Value + 1, Editor.CurrentAnim.DirectXAnimation.KeyFrames.Count);

        Editor.CurrentAnim.EditKeyFrames(animation => KeyFrameEdits.Insert(animation, index, [.. Enumerable.Range(0, count).Select(_ => keyFrame.Clone())]));
        _timeline.ReadKeyFrames();
    }

    [RelayCommand]
    private void DeleteFrame()
    {
        if (_context.TrackBar is not { } trackBar || !RequireSelection(trackBar))
            return;

        string frames = trackBar.SelectionSize == 1 ? " " + trackBar.Value : "s " + trackBar.Selection.X + "-" + trackBar.Selection.Y;

        if (UserDialogs.Show(_context.Owner, "Do you really want to delete frame" + frames + "?", "Confirm", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != MessageBoxOutcome.No)
            DeleteSelectedFrames(trackBar);
    }

    private void DeleteSelectedFrames(AnimationTrackBar trackBar)
    {
        Editor.UndoManager.PushAnimationChanged(Editor, Editor.CurrentAnim);

        int start = trackBar.Selection.X;
        int end = trackBar.Selection.Y;
        int cursor = trackBar.Value;

        Editor.CurrentAnim.EditKeyFrames(animation => KeyFrameEdits.Delete(animation, start, end));

        trackBar.ResetSelection();
        _timeline.ReadKeyFrames();

        // The cursor stays on its frame, or goes to the first one after the deleted ones.
        if (Editor.CurrentAnim.DirectXAnimation.KeyFrames.Count == 0)
            trackBar.Value = 0;
        else if (cursor < start)
            trackBar.Value = cursor;
        else
            trackBar.Value = cursor > end ? start + (cursor - end - 1) : start;

        _context.Panel?.Invalidate();
    }

    [RelayCommand]
    private void DeleteEveryNthFrame()
    {
        if (_context.TrackBar is null || Editor.CurrentAnim is null)
            return;

        if (AskForNumber("Delete every nth frame", "Enter number", "2", minimum: 2) is not { } step)
            return;

        Editor.UndoManager.PushAnimationChanged(Editor, Editor.CurrentAnim);
        Editor.CurrentAnim.EditKeyFrames(animation => KeyFrameEdits.DeleteEveryNth(animation, step));
        ShowNewFrames();
    }

    [RelayCommand]
    private void CutFrame()
    {
        if (_context.TrackBar is not { } trackBar || !RequireSelection(trackBar))
            return;

        CopySelectedFrames(trackBar);
        DeleteSelectedFrames(trackBar);
    }

    [RelayCommand]
    private void CopyFrame()
    {
        if (_context.TrackBar is not { } trackBar || !RequireSelection(trackBar))
            return;

        CopySelectedFrames(trackBar);
        trackBar.Highlight(trackBar.Selection.X, trackBar.Selection.Y);
    }

    private void CopySelectedFrames(AnimationTrackBar trackBar)
    {
        _clipboard.Clear();

        for (int i = trackBar.Selection.X; i <= trackBar.Selection.Y; i++)
            _clipboard.Add(Editor.CurrentAnim.DirectXAnimation.KeyFrames[i].Clone());
    }

    [RelayCommand]
    private void PasteFrame()
    {
        if (_context.TrackBar is not { } trackBar || _context.Panel is not { } panel || Editor.CurrentAnim is null)
            return;

        if (_clipboard.Count == 0)
        {
            _context.ShowPopup(AnimationEditorContext.Localize("MsgNothingToPaste"), PopupType.Warning);
            return;
        }

        Editor.UndoManager.PushAnimationChanged(Editor, Editor.CurrentAnim);

        bool replaces = !trackBar.SelectionIsEmpty;
        int start = replaces ? trackBar.Selection.X : trackBar.Value;
        int end = replaces ? trackBar.Selection.Y : trackBar.Value;
        int cursor = replaces && trackBar.Value >= start && trackBar.Value <= end ? -1 : trackBar.Value;

        WadKeyFrame[] pasted = [.. _clipboard.Select(static keyFrame => keyFrame.ToWad())];

        Editor.CurrentAnim.EditKeyFrames(replaces
            ? animation => KeyFrameEdits.Replace(animation, start, end, pasted)
            : animation => KeyFrameEdits.Insert(animation, start, pasted));

        _timeline.ReadKeyFrames();

        int lastPasted = start + pasted.Length - 1;

        if (cursor == -1 || cursor > trackBar.Maximum)
            trackBar.Value = lastPasted;
        else if (cursor < start)
            trackBar.Value = cursor;
        else
            trackBar.Value = lastPasted + (cursor - end) + (replaces ? 0 : 1);

        trackBar.ResetSelection();
        trackBar.Highlight(start, lastPasted);
        panel.Invalidate();
    }

    [RelayCommand]
    private void Interpolate()
    {
        if (_context.TrackBar is not { } trackBar || !RequireSelection(trackBar))
            return;

        string between = MathC.Clamp(trackBar.Selection.Y - trackBar.Selection.X - 1, 0, int.MaxValue).ToString();

        if (InputBox.Show(_context.Owner, "Interpolation", "Enter number of interpolated frames:", between) is not { } input)
            return;

        if (!int.TryParse(input, out int count))
            count = 3;

        count = Math.Max(count, 0);

        Editor.UndoManager.PushAnimationChanged(Editor, Editor.CurrentAnim);

        // The last frame alone leads to the first one, for an animation that repeats.
        int start = trackBar.Selection.X;
        int end = trackBar.SelectionSize == 1 && trackBar.Selection.Y == trackBar.Maximum ? trackBar.Minimum : trackBar.Selection.Y;

        Editor.CurrentAnim.EditKeyFrames(animation => KeyFrameEdits.Interpolate(animation, start, end, count));

        _timeline.ReadKeyFrames();
        trackBar.Highlight(start, start + count + 1);
        trackBar.ResetSelection();
        trackBar.Value = start + count + 1;
        _context.ShowPopup(AnimationEditorContext.Localize("MsgInterpolated", count, start, end), PopupType.Info);
    }

    [RelayCommand]
    private void Reverse()
    {
        if (_context.TrackBar is not { } trackBar || _context.Panel is null || !Editor.ValidAnimationAndFrames)
            return;

        Editor.UndoManager.PushAnimationChanged(Editor, Editor.CurrentAnim);

        (int start, int end) = GetRange();

        Editor.CurrentAnim.EditKeyFrames(animation => AnimationFrameLinks.MoveCommands(animation, KeyFrameEdits.Reverse(animation, start, end)));
        _dialogs.ReloadAnimCommands();
        ShowChangedFrames(trackBar, start, end);
    }

    [RelayCommand]
    private void Mirror()
    {
        if (_context.TrackBar is not { } trackBar || _context.Panel is not { } panel || !Editor.ValidAnimationAndFrames)
            return;

        (int start, int end) = GetRange();

        Editor.CurrentAnim.StoreKeyFrames();

        bool flipsDepth = KeyFrameEdits.MirrorFlipsDepth(Editor.CurrentAnim.WadAnimation.KeyFrames);
        var bonePairs = panel.Model.GetBonePairs(flipsDepth);

        if (bonePairs is null || bonePairs.Count == 0)
        {
            _context.ShowPopup(AnimationEditorContext.Localize("MsgNoBonesMirror"), PopupType.Error);
            return;
        }

        if (flipsDepth)
            _context.ShowPopup(AnimationEditorContext.Localize("MsgBrokenIdentityRotation"), PopupType.Warning);

        Editor.UndoManager.PushAnimationChanged(Editor, Editor.CurrentAnim);
        Editor.CurrentAnim.EditKeyFrames(animation => KeyFrameEdits.Mirror(animation, bonePairs, start, end));

        // HACK: bounce undo so bounding box and translation update correctly.
        Editor.UndoManager.Undo();
        Editor.UndoManager.Redo();

        if (!flipsDepth && Editor.Moveable.Id.TypeId != 0 && Editor.Moveable.Meshes.Count > 3)
            _context.ShowPopup("Animation mirroring may fail on certain non-Lara models.\nPlease check animation integrity.", PopupType.Info);

        ShowChangedFrames(trackBar, start, end);
    }

    [RelayCommand]
    private void ResampleAnimation()
    {
        if (Editor.CurrentAnim is null)
            return;

        if (AskForNumber("Resample animation", "Enter resample multiplier (speed)", "2", minimum: 2) is not { } multiplier)
            return;

        Editor.UndoManager.PushAnimationChanged(Editor, Editor.CurrentAnim);
        Editor.CurrentAnim.EditKeyFrames(animation => AnimationFrameLinks.MoveCommands(animation, KeyFrameEdits.Resample(animation, multiplier)));
        _dialogs.ReloadAnimCommands();
        ShowNewFrames();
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
        ShowNewFrames();
    }

    // The frames changed in their places.
    private void ShowChangedFrames(AnimationTrackBar trackBar, int start, int end)
    {
        trackBar.Highlight(start, end);
        _timeline.SelectFrame();
    }

    // The animation has other frames than before.
    private void ShowNewFrames()
    {
        if (_context.TrackBar is not { } trackBar)
            return;

        _context.IsSaved = false;
        _list.Show(Editor.CurrentAnim);
        trackBar.Highlight();
    }

    // The first and the last key frame to work on: the selected ones, or all of them.
    private (int Start, int End) GetRange()
        => Editor.SelectionIsEmpty ? (0, Editor.CurrentAnim.DirectXAnimation.KeyFrames.Count - 1) : (Editor.Selection.X, Editor.Selection.Y);

    private int? AskForNumber(string title, string question, string proposal, int minimum)
    {
        if (InputBox.Show(_context.Owner, title, question, proposal) is not { } input)
            return null;

        if (int.TryParse(input, out int number) && number >= minimum)
            return number;

        _context.ShowPopup(AnimationEditorContext.Localize("MsgNumberGreaterThanOne"), PopupType.Error);

        return null;
    }

    // Tells the user what is missing when there are no selected key frames to work on.
    private bool RequireSelection(AnimationTrackBar trackBar)
    {
        string? missing = trackBar.SelectionIsEmpty ? "MsgNoFramesSelected"
            : Editor.CurrentAnim is null ? "MsgNoAnimationSelected"
            : Editor.CurrentAnim.DirectXAnimation.KeyFrames.Count == 0 ? "MsgNoFrames"
            : null;

        if (missing is not null)
            _context.ShowPopup(AnimationEditorContext.Localize(missing), PopupType.Error);

        return missing is null;
    }
}
