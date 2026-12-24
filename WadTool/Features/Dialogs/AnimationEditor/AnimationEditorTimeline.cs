#nullable enable

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System;
using System.Collections.Generic;
using TombLib;
using TombLib.Graphics;

namespace WadTool.Features.Dialogs.AnimEditor;

/// <summary>The place in the current animation: the cursor and the selection of the track bar, the game frame that it stands for, and the text about them.</summary>
public sealed partial class AnimationEditorTimeline : ObservableObject
{
    private readonly AnimationEditorContext _context;
    private readonly AnimationEditorParameters _parameters;
    private readonly AnimationEditorKeyFrame _keyFrame;
    private readonly AnimationEditorSounds _sounds;

    [ObservableProperty] private string _statusText = string.Empty;

    /// <summary>Initializes the timeline of an editor.</summary>
    /// <param name="context">What the parts of the editor share.</param>
    /// <param name="parameters">The fields that show the end frame.</param>
    /// <param name="keyFrame">The fields that show the key frame at the cursor.</param>
    /// <param name="sounds">The preview that plays the sounds of a frame.</param>
    internal AnimationEditorTimeline(AnimationEditorContext context, AnimationEditorParameters parameters, AnimationEditorKeyFrame keyFrame, AnimationEditorSounds sounds)
    {
        _context = context;
        _parameters = parameters;
        _keyFrame = keyFrame;
        _sounds = sounds;
    }

    /// <summary>Gets or sets the game frame. The playback stops between the key frames of an animation that has fewer of them than game frames.</summary>
    internal int GameFrame { get; set; }

    private AnimationEditor Editor => _context.Editor;

    /// <summary>Called by the timeline panel when the cursor moved.</summary>
    public void OnCursorChanged() => SelectFrame();

    /// <summary>Called by the timeline panel when the selection of the key frames changed.</summary>
    public void OnSelectionChanged()
    {
        if (_context.TrackBar is not { } trackBar)
            return;

        Editor.Selection = trackBar.SelectionIsEmpty ? new VectorInt2(-1, -1) : trackBar.Selection;
        UpdateStatus();
    }

    /// <summary>Shows the key frame at the cursor.</summary>
    /// <param name="progress">The way to the next key frame, from 0 to 1, for a pose of the playback between the two. The fields show the key frame only without it.</param>
    internal void SelectFrame(float progress = -1.0f)
    {
        if (_context.Panel is not { } panel || _context.TrackBar is not { } trackBar || !Editor.ValidAnimationAndFrames)
            return;

        List<KeyFrame> keyFrames = Editor.CurrentAnim.DirectXAnimation.KeyFrames;
        int index = Math.Min(trackBar.Value, keyFrames.Count - 1);

        Editor.CurrentFrameIndex = index;

        if (progress > 0.0f)
        {
            int next = Math.Min(index + 1, keyFrames.Count - 1);

            panel.Model.BuildAnimationPose(keyFrames[index], keyFrames[next], Math.Min(progress, 1.0f));
        }
        else
        {
            panel.Model.BuildAnimationPose(keyFrames[index]);
            ReadKeyFrames();
            _keyFrame.Read();
        }

        panel.Invalidate();
        _sounds.Play(GameFrame);
        UpdateStatus();
    }

    /// <summary>Follows the number of the key frames of the current animation, and the end frame that comes from it.</summary>
    internal void ReadKeyFrames()
    {
        if (_context.TrackBar is not { } trackBar)
            return;

        if (!Editor.ValidAnimationAndFrames)
        {
            StatusText = string.Empty;
            return;
        }

        GameFrame = trackBar.Value * Editor.CurrentAnim.WadAnimation.FrameRate;
        trackBar.Minimum = 0;
        trackBar.Maximum = Editor.CurrentAnim.DirectXAnimation.KeyFrames.Count - 1;
        _parameters.ReadEndFrame();
        UpdateStatus();
    }

    /// <summary>
    /// After a switch to another animation the timeline still holds the keyframe index of the previous one, so the pose built
    /// from it (and the interpolation base of the following ticks) is wrong. Moves the timeline to the keyframe of the new
    /// position without disturbing the frame counter.
    /// </summary>
    internal void MoveToGameFrame()
    {
        if (_context.TrackBar is not { } trackBar || Editor.CurrentAnim is null)
            return;

        int frameRate = Math.Max((int)Editor.CurrentAnim.WadAnimation.FrameRate, 1);
        int index = Math.Clamp(GameFrame / frameRate, 0, Math.Max(trackBar.Maximum, 0));
        int gameFrame = GameFrame;

        if (trackBar.Value != index)
            trackBar.Value = index;
        else
            SelectFrame();

        GameFrame = gameFrame;
    }

    /// <summary>Shows the frame, the key frame and the selection in the status text.</summary>
    internal void UpdateStatus()
    {
        if (_context.TrackBar is not { } trackBar || !Editor.ValidAnimationAndFrames)
        {
            StatusText = string.Empty;
            return;
        }

        StatusText = "Frame: " + GameFrame + " / " + Math.Max(Editor.GetRealNumberOfFrames() - 1, 0) +
                     "   Keyframe: " + trackBar.Value + " / " + Math.Max(Editor.CurrentAnim.DirectXAnimation.KeyFrames.Count - 1, 0);

        if (!trackBar.SelectionIsEmpty)
        {
            StatusText += "   Selected keyframe";

            if (trackBar.SelectionSize == 1)
                StatusText += ": " + trackBar.Selection.X;
            else
                StatusText += "s: " + trackBar.Selection.X + " to " + trackBar.Selection.Y;
        }
    }

    /// <summary>Steps one frame and wraps around at the ends (keyboard navigation).</summary>
    /// <param name="forward">Whether the cursor goes to the next frame.</param>
    public void StepFrameLooping(bool forward)
    {
        if (forward)
            _context.TrackBar?.ValueLoopInc();
        else
            _context.TrackBar?.ValueLoopDec();
    }

    /// <summary>Marks the start (in) or end (out) of the frame selection at the current frame.</summary>
    /// <param name="start">Whether the cursor is the start.</param>
    public void MarkSelection(bool start)
    {
        if (_context.TrackBar is not { } trackBar)
            return;

        if (start)
            trackBar.SelectionStart = trackBar.Value;
        else
            trackBar.SelectionEnd = trackBar.Value;
    }

    [RelayCommand]
    private void GotoStart()
    {
        if (_context.TrackBar is { } trackBar)
            trackBar.Value = trackBar.Minimum;
    }

    [RelayCommand]
    private void GotoPrev()
    {
        if (_context.TrackBar is { } trackBar && trackBar.Value > trackBar.Minimum)
            trackBar.Value--;
    }

    [RelayCommand]
    private void GotoNext()
    {
        if (_context.TrackBar is { } trackBar && trackBar.Value < trackBar.Maximum)
            trackBar.Value++;
    }

    [RelayCommand]
    private void GotoEnd()
    {
        if (_context.TrackBar is { } trackBar)
            trackBar.Value = trackBar.Maximum;
    }

    [RelayCommand]
    private void MarkIn() => MarkSelection(true);

    [RelayCommand]
    private void MarkOut() => MarkSelection(false);

    [RelayCommand]
    private void SelectAll() => _context.TrackBar?.SelectAll();

    [RelayCommand]
    private void ClearSelection() => _context.TrackBar?.ResetSelection();
}
