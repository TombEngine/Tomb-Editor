#nullable enable

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System.Collections.Generic;
using System.Numerics;
using TombLib;

namespace WadTool.Features.Dialogs.AnimEditor;

/// <summary>The tools of the bounding boxes, which work on the selected key frames, or on all of them without a selection.</summary>
public sealed partial class AnimationEditorBoundingBox : ObservableObject
{
    private readonly AnimationEditorContext _context;
    private readonly AnimationEditorSkeleton _skeleton;
    private readonly AnimationEditorKeyFrame _keyFrame;

    [ObservableProperty] private double _growX, _growY, _growZ;

    /// <summary>Initializes the bounding box tools of an editor.</summary>
    /// <param name="context">What the parts of the editor share.</param>
    /// <param name="skeleton">The bones that a box is calculated from.</param>
    /// <param name="keyFrame">The fields that show the box of the key frame at the cursor.</param>
    internal AnimationEditorBoundingBox(AnimationEditorContext context, AnimationEditorSkeleton skeleton, AnimationEditorKeyFrame keyFrame)
    {
        _context = context;
        _skeleton = skeleton;
        _keyFrame = keyFrame;
    }

    private AnimationEditor Editor => _context.Editor;

    [RelayCommand]
    private void CalcBoundingBox() => Calculate(false);

    [RelayCommand]
    private void ClearBoundingBox() => Calculate(true);

    [RelayCommand]
    private void CalculateCurrentFrameBoundingBox() => CalculateCurrentFrame(false);

    [RelayCommand]
    private void DeleteCurrentFrameBoundingBox() => CalculateCurrentFrame(true);

    [RelayCommand]
    private void GrowBoundingBox() => Inflate(new Vector3((float)GrowX, (float)GrowY, (float)GrowZ));

    [RelayCommand]
    private void ShrinkBoundingBox() => Inflate(new Vector3((float)-GrowX, (float)-GrowY, (float)-GrowZ));

    private void Calculate(bool clear)
    {
        if (_context.Panel is not { } panel || _context.TrackBar is null || !Editor.ValidAnimationAndFrames)
            return;

        Editor.UndoManager.PushAnimationChanged(Editor, Editor.CurrentAnim);

        (int start, int end) = GetRange();

        for (int i = start; i < end; i++)
            CalculateFrame(i, clear);

        panel.Model.BuildAnimationPose(Editor.CurrentKeyFrame);
        panel.Invalidate();
    }

    private void CalculateCurrentFrame(bool clear)
    {
        if (_context.Panel is null || _context.TrackBar is not { } trackBar || !Editor.ValidAnimationAndFrames)
            return;

        Editor.UndoManager.PushAnimationChanged(Editor, Editor.CurrentAnim);
        CalculateFrame(trackBar.Value, clear);
    }

    private void CalculateFrame(int index, bool clear)
    {
        if (_context.Panel is not { } panel)
            return;

        List<int> bones = _skeleton.GetChecked();
        var keyFrame = Editor.CurrentAnim.DirectXAnimation.KeyFrames[index];

        panel.Model.BuildAnimationPose(keyFrame);

        if (clear || bones.Count == 0)
            keyFrame.BoundingBox = new BoundingBox();
        else
            keyFrame.CalculateBoundingBox(panel.Model, panel.Skin, bones);

        if (index == _context.TrackBar?.Value)
        {
            _keyFrame.Read();
            panel.Invalidate();
        }

        _context.IsSaved = false;
    }

    private void Inflate(Vector3 value)
    {
        if (_context.TrackBar is null || !Editor.ValidAnimationAndFrames || value.Length() == 0.0f)
            return;

        Editor.UndoManager.PushAnimationChanged(Editor, Editor.CurrentAnim);

        (int start, int end) = GetRange();

        for (int i = start; i < end; i++)
        {
            var keyFrame = Editor.CurrentAnim.DirectXAnimation.KeyFrames[i];

            keyFrame.BoundingBox = keyFrame.BoundingBox.Inflate(value);
        }

        _keyFrame.Read();
        _context.Panel?.Invalidate();
    }

    // The first key frame to work on and the one behind the last.
    private (int Start, int End) GetRange()
        => _context.TrackBar is { SelectionIsEmpty: false } trackBar
            ? (trackBar.Selection.X, trackBar.Selection.Y + 1)
            : (0, Editor.CurrentAnim.DirectXAnimation.KeyFrames.Count);
}
