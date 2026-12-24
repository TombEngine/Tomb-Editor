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

    // The bone of the selected mesh, or the root without one.
    private int BoneIndex => _context.Panel is { SelectedMesh: { } mesh } panel ? panel.Model.Meshes.IndexOf(mesh) : 0;

    /// <summary>Reads the fields from the key frame at the cursor and the selected bone. They stay as they are when there is no key frame.</summary>
    public void Read()
    {
        if (_context.Panel is not { } panel || Editor.CurrentKeyFrame is not { } keyFrame)
            return;

        _isReading = true;

        int bone = BoneIndex;

        RotationX = MathC.RadToDeg(keyFrame.Rotations[bone].X);
        RotationY = MathC.RadToDeg(keyFrame.Rotations[bone].Y);
        RotationZ = MathC.RadToDeg(keyFrame.Rotations[bone].Z);
        TranslationX = keyFrame.Translations[0].X;
        TranslationY = keyFrame.Translations[0].Y;
        TranslationZ = keyFrame.Translations[0].Z;

        if (TransformModeIndex < 0)
            TransformModeIndex = 0;

        BBoxMinX = keyFrame.BoundingBox.Minimum.X;
        BBoxMinY = keyFrame.BoundingBox.Minimum.Y;
        BBoxMinZ = keyFrame.BoundingBox.Minimum.Z;
        BBoxMaxX = keyFrame.BoundingBox.Maximum.X;
        BBoxMaxY = keyFrame.BoundingBox.Maximum.Y;
        BBoxMaxZ = keyFrame.BoundingBox.Maximum.Z;

        string boneName = panel.Model.Bones[bone].Name;

        TransformHeader = "Transform (" + (string.IsNullOrEmpty(boneName) ? "Bone " + bone : boneName) + ")";
        _isReading = false;
    }

    partial void OnBBoxMinXChanged(double value) => SetBoundingBox();
    partial void OnBBoxMinYChanged(double value) => SetBoundingBox();
    partial void OnBBoxMinZChanged(double value) => SetBoundingBox();
    partial void OnBBoxMaxXChanged(double value) => SetBoundingBox();
    partial void OnBBoxMaxYChanged(double value) => SetBoundingBox();
    partial void OnBBoxMaxZChanged(double value) => SetBoundingBox();

    // The selected key frames change by the same amount as the one at the cursor.
    private void SetBoundingBox([CallerMemberName] string field = "")
    {
        if (_context.TrackBar is not { } trackBar || _isReading || !Editor.ValidAnimationAndFrames)
            return;

        var keyFrames = Editor.CurrentAnim.DirectXAnimation.KeyFrames;
        int cursor = trackBar.Value;
        BoundingBox before = keyFrames[cursor].BoundingBox;
        var minimum = new Vector3((float)BBoxMinX, (float)BBoxMinY, (float)BBoxMinZ);
        var maximum = new Vector3((float)BBoxMaxX, (float)BBoxMaxY, (float)BBoxMaxZ);

        if (minimum == before.Minimum && maximum == before.Maximum)
            return;

        Vector3 minimumChange = minimum - before.Minimum;
        Vector3 maximumChange = maximum - before.Maximum;
        int start = Editor.SelectionIsEmpty ? cursor : Editor.Selection.X;
        int end = Editor.SelectionIsEmpty ? cursor : Editor.Selection.Y;

        Editor.Edit.Push((field, cursor, start, end), () => new BoundingBoxesUndoInstance(Editor, Editor.CurrentAnim, start, end));

        for (int i = start; i <= end; i++)
        {
            BoundingBox box = keyFrames[i].BoundingBox;

            box.Minimum += minimumChange;
            box.Maximum += maximumChange;
            keyFrames[i].BoundingBox = box;
        }

        _context.Redraw();
    }

    partial void OnTransformModeIndexChanged(int value)
    {
        Editor.TransformMode = (AnimTransformMode)value;

        if (Editor.IsTransforming)
            UpdateTransform();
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
        Editor.UpdateTransform(BoneIndex,
            new Vector3(MathC.DegToRad((float)RotationX), MathC.DegToRad((float)RotationY), MathC.DegToRad((float)RotationZ)),
            new Vector3((float)TranslationX, (float)TranslationY, (float)TranslationZ));

        panel.Model.BuildAnimationPose(Editor.CurrentKeyFrame);
        panel.Invalidate();
    }
}
