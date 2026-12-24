#nullable enable

using CommunityToolkit.Mvvm.ComponentModel;
using System.Numerics;
using System.Runtime.CompilerServices;
using TombLib;
using TombLib.Graphics;
using WadTool.Features.Dialogs.AnimEditor.UndoSteps;

namespace WadTool.Features.Dialogs.AnimEditor;

/// <summary>The numbers of the key frame at the cursor: the rotation of the selected bone, the position of the moveable and the bounding box. A change goes to the selected key frames too.</summary>
public sealed partial class AnimationEditorKeyFrame : ObservableObject
{
    private readonly AnimationEditorContext _context;
    private readonly AnimBlendPreviewState _blend;

    // Whether the fields are read from the key frame, which changes nothing of it.
    private bool _isReading;

    [ObservableProperty] private string _transformHeader = "Transform";
    [ObservableProperty] private int _transformModeIndex;
    [ObservableProperty] private double _rotationX, _rotationY, _rotationZ;
    [ObservableProperty] private double _translationX, _translationY, _translationZ;
    [ObservableProperty] private double _bBoxMinX, _bBoxMinY, _bBoxMinZ, _bBoxMaxX, _bBoxMaxY, _bBoxMaxZ;

    /// <summary>Initializes the key frame fields of an editor.</summary>
    /// <param name="context">What the parts of the editor share.</param>
    /// <param name="blend">The blend of the playback. The pose is no key frame while it goes on, so nothing can be typed.</param>
    internal AnimationEditorKeyFrame(AnimationEditorContext context, AnimBlendPreviewState blend)
    {
        _context = context;
        _blend = blend;
    }

    private AnimationEditor Editor => _context.Editor;

    /// <summary>Reads the current keyframe's per-bone rotation/translation + bounding box into the UI.</summary>
    public void Read()
    {
        if (_context.Panel is not { } panel || Editor.CurrentKeyFrame is null)
            return;

        _isReading = true;
        int meshIndex = panel.SelectedMesh is null ? 0 : panel.Model.Meshes.IndexOf(panel.SelectedMesh);

        RotationX = MathC.RadToDeg(Editor.CurrentKeyFrame.Rotations[meshIndex].X);
        RotationY = MathC.RadToDeg(Editor.CurrentKeyFrame.Rotations[meshIndex].Y);
        RotationZ = MathC.RadToDeg(Editor.CurrentKeyFrame.Rotations[meshIndex].Z);
        TranslationX = Editor.CurrentKeyFrame.Translations[0].X;
        TranslationY = Editor.CurrentKeyFrame.Translations[0].Y;
        TranslationZ = Editor.CurrentKeyFrame.Translations[0].Z;
        if (TransformModeIndex < 0) TransformModeIndex = 0;

        BBoxMinX = Editor.CurrentKeyFrame.BoundingBox.Minimum.X;
        BBoxMinY = Editor.CurrentKeyFrame.BoundingBox.Minimum.Y;
        BBoxMinZ = Editor.CurrentKeyFrame.BoundingBox.Minimum.Z;
        BBoxMaxX = Editor.CurrentKeyFrame.BoundingBox.Maximum.X;
        BBoxMaxY = Editor.CurrentKeyFrame.BoundingBox.Maximum.Y;
        BBoxMaxZ = Editor.CurrentKeyFrame.BoundingBox.Maximum.Z;

        var boneName = panel.Model.Bones[meshIndex].Name;
        if (string.IsNullOrEmpty(boneName)) boneName = "Bone " + meshIndex;
        TransformHeader = "Transform (" + boneName + ")";
        _isReading = false;
    }

    partial void OnBBoxMinXChanged(double value) => SetBoundingBox();
    partial void OnBBoxMinYChanged(double value) => SetBoundingBox();
    partial void OnBBoxMinZChanged(double value) => SetBoundingBox();
    partial void OnBBoxMaxXChanged(double value) => SetBoundingBox();
    partial void OnBBoxMaxYChanged(double value) => SetBoundingBox();
    partial void OnBBoxMaxZChanged(double value) => SetBoundingBox();

    private void SetBoundingBox([CallerMemberName] string field = "")
    {
        if (_context.TrackBar is not { } trackBar || _isReading || !Editor.ValidAnimationAndFrames) return;
        var bb = Editor.CurrentAnim.DirectXAnimation.KeyFrames[trackBar.Value].BoundingBox;
        var newMin = new Vector3((float)BBoxMinX, (float)BBoxMinY, (float)BBoxMinZ);
        var newMax = new Vector3((float)BBoxMaxX, (float)BBoxMaxY, (float)BBoxMaxZ);
        if (newMin == bb.Minimum && newMax == bb.Maximum) return;

        var deltaMin = newMin - bb.Minimum;
        var deltaMax = newMax - bb.Maximum;

        int start = trackBar.Value, end = trackBar.Value;
        if (!Editor.SelectionIsEmpty) { start = Editor.Selection.X; end = Editor.Selection.Y; }

        Editor.Edit.Push((field, trackBar.Value, start, end), () => new BoundingBoxesUndoInstance(Editor, Editor.CurrentAnim, start, end));

        for (int i = start; i <= end; i++)
        {
            var bb2 = Editor.CurrentAnim.DirectXAnimation.KeyFrames[i].BoundingBox;
            bb2.Minimum += deltaMin;
            bb2.Maximum += deltaMax;
            Editor.CurrentAnim.DirectXAnimation.KeyFrames[i].BoundingBox = bb2;
        }
        _context.Redraw();
    }

    partial void OnTransformModeIndexChanged(int value)
    {
        Editor.TransformMode = (AnimTransformMode)value;
        if (!_isReading && Editor.IsTransforming) UpdateTransform();
    }

    partial void OnRotationXChanged(double value) => UpdateTransform();
    partial void OnRotationYChanged(double value) => UpdateTransform();
    partial void OnRotationZChanged(double value) => UpdateTransform();
    partial void OnTranslationXChanged(double value) => UpdateTransform();
    partial void OnTranslationYChanged(double value) => UpdateTransform();
    partial void OnTranslationZChanged(double value) => UpdateTransform();

    private void UpdateTransform()
    {
        if (_context.Panel is not { } panel || _isReading || Editor.CurrentKeyFrame is null)
            return;

        // Block modifications during blend preview.
        if (_blend.IsActive && _context.Configuration.AnimationEditor_ChainPlayback)
            return;

        // The editor pushes the undo entry itself on the first change.
        int meshIndex = panel.SelectedMesh is null ? 0 : panel.Model.Meshes.IndexOf(panel.SelectedMesh);
        Editor.UpdateTransform(meshIndex,
            new Vector3(MathC.DegToRad((float)RotationX), MathC.DegToRad((float)RotationY), MathC.DegToRad((float)RotationZ)),
            new Vector3((float)TranslationX, (float)TranslationY, (float)TranslationZ));
        panel.Model.BuildAnimationPose(Editor.CurrentKeyFrame);
        panel.Invalidate();
    }
}
