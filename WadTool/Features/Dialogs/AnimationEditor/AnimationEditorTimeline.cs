#nullable enable

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System;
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

    /// <summary>Called by the window when the timeline cursor changes.</summary>
    public void OnCursorChanged() => SelectFrame();

    /// <summary>Called by the window when the timeline selection changes (drives bounding-box range edits).</summary>
    public void OnSelectionChanged()
    {
        if (_context.TrackBar is not { } trackBar) return;
        Editor.Selection = trackBar.SelectionIsEmpty ? new VectorInt2(-1, -1) : trackBar.Selection;
        UpdateStatus();
    }

    internal void SelectFrame(float k = -1.0f)
    {
        if (_context.Panel is not { } panel || _context.TrackBar is not { } trackBar || !Editor.ValidAnimationAndFrames)
            return;

        int frameIndex = trackBar.Value;
        var keyFrames = Editor.CurrentAnim.DirectXAnimation.KeyFrames;
        if (frameIndex >= keyFrames.Count)
            frameIndex = keyFrames.Count - 1;

        Editor.CurrentFrameIndex = frameIndex;

        if (k > 0)
        {
            int nextIndex = frameIndex < keyFrames.Count - 1 ? frameIndex + 1 : frameIndex;
            k = Math.Min(k, 1);
            panel.Model.BuildAnimationPose(keyFrames[frameIndex], keyFrames[nextIndex], k);
        }
        else
        {
            panel.Model.BuildAnimationPose(keyFrames[frameIndex]);
            ReadKeyFrames();
            _keyFrame.Read();
        }

        panel.Invalidate();
        _sounds.Play(GameFrame);
        UpdateStatus();
    }

    internal void ReadKeyFrames()
    {
        if (_context.TrackBar is not { } trackBar) return;
        if (Editor.ValidAnimationAndFrames)
        {
            GameFrame = trackBar.Value * Editor.CurrentAnim.WadAnimation.FrameRate;
            trackBar.Minimum = 0;
            trackBar.Maximum = Editor.CurrentAnim.DirectXAnimation.KeyFrames.Count - 1;
            _parameters.ReadEndFrame();
            UpdateStatus();
        }
        else
            StatusText = string.Empty;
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

        var frameRate = Math.Max((int)Editor.CurrentAnim.WadAnimation.FrameRate, 1);
        var keyFrameIndex = Math.Clamp(GameFrame / frameRate, 0, Math.Max(trackBar.Maximum, 0));
        var frameCount = GameFrame;

        if (trackBar.Value != keyFrameIndex)
            trackBar.Value = keyFrameIndex;
        else
            SelectFrame();

        GameFrame = frameCount;
    }

    internal void UpdateStatus()
    {
        if (_context.TrackBar is not { } trackBar || Editor.CurrentAnim is null || Editor.CurrentAnim.DirectXAnimation.KeyFrames.Count == 0)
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
    public void StepFrameLooping(bool forward)
    {
        if (_context.TrackBar is not { } trackBar)
            return;

        if (forward)
            trackBar.ValueLoopInc();
        else
            trackBar.ValueLoopDec();
    }

    /// <summary>Marks the start (in) or end (out) of the frame selection at the current frame.</summary>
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
    private void GotoStart() { if (_context.TrackBar is { } trackBar) trackBar.Value = trackBar.Minimum; }

    [RelayCommand]
    private void GotoPrev() { if (_context.TrackBar is { } trackBar && trackBar.Value > trackBar.Minimum) trackBar.Value--; }

    [RelayCommand]
    private void GotoNext() { if (_context.TrackBar is { } trackBar && trackBar.Value < trackBar.Maximum) trackBar.Value++; }

    [RelayCommand]
    private void GotoEnd() { if (_context.TrackBar is { } trackBar) trackBar.Value = trackBar.Maximum; }

    [RelayCommand]
    private void MarkIn() => MarkSelection(true);

    [RelayCommand]
    private void MarkOut() => MarkSelection(false);

    [RelayCommand]
    private void SelectAll() => _context.TrackBar?.SelectAll();

    [RelayCommand]
    private void ClearSelection() => _context.TrackBar?.ResetSelection();
}
