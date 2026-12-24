#nullable enable

using System;
using System.Runtime.CompilerServices;
using TombLib.Types;
using TombLib.Utils;
using TombLib.Wad.Catalog;
using WadTool.Features.Dialogs.AnimEditor.UndoSteps;

namespace WadTool.Features.Dialogs.AnimEditor;

/// <summary>Bounding box fields and per-bone transform.</summary>
public partial class AnimationEditorWindowViewModel
{
    // ---- Bounding box ----

    partial void OnBBoxMinXChanged(double value) => SetBoundingBox();
    partial void OnBBoxMinYChanged(double value) => SetBoundingBox();
    partial void OnBBoxMinZChanged(double value) => SetBoundingBox();
    partial void OnBBoxMaxXChanged(double value) => SetBoundingBox();
    partial void OnBBoxMaxYChanged(double value) => SetBoundingBox();
    partial void OnBBoxMaxZChanged(double value) => SetBoundingBox();

    private void SetBoundingBox([CallerMemberName] string field = "")
    {
        if (_timeline is null || !_allowUpdate || !_editor.ValidAnimationAndFrames) return;
        var bb = _editor.CurrentAnim.DirectXAnimation.KeyFrames[_timeline.Value].BoundingBox;
        var newMin = new System.Numerics.Vector3((float)BBoxMinX, (float)BBoxMinY, (float)BBoxMinZ);
        var newMax = new System.Numerics.Vector3((float)BBoxMaxX, (float)BBoxMaxY, (float)BBoxMaxZ);
        if (newMin == bb.Minimum && newMax == bb.Maximum) return;

        var deltaMin = newMin - bb.Minimum;
        var deltaMax = newMax - bb.Maximum;

        int start = _timeline.Value, end = _timeline.Value;
        if (!_editor.SelectionIsEmpty) { start = _editor.Selection.X; end = _editor.Selection.Y; }

        _editor.Edit.Push((field, _timeline.Value, start, end), () => new BoundingBoxesUndoInstance(_editor, _editor.CurrentAnim, start, end));

        for (int i = start; i <= end; i++)
        {
            var bb2 = _editor.CurrentAnim.DirectXAnimation.KeyFrames[i].BoundingBox;
            bb2.Minimum += deltaMin;
            bb2.Maximum += deltaMax;
            _editor.CurrentAnim.DirectXAnimation.KeyFrames[i].BoundingBox = bb2;
        }
        _context.Redraw();
    }

    // ---- Per-bone transform ----

    partial void OnTransformModeIndexChanged(int value)
    {
        _editor.TransformMode = (AnimTransformMode)value;
        if (_allowUpdate && _editor.IsTransforming) UpdateTransform();
    }

    partial void OnRotationXChanged(double value) => UpdateTransform();
    partial void OnRotationYChanged(double value) => UpdateTransform();
    partial void OnRotationZChanged(double value) => UpdateTransform();
    partial void OnTranslationXChanged(double value) => UpdateTransform();
    partial void OnTranslationYChanged(double value) => UpdateTransform();
    partial void OnTranslationZChanged(double value) => UpdateTransform();

    private void UpdateTransform()
    {
        if (_panel is null || !_allowUpdate || _editor.CurrentKeyFrame is null)
            return;

        // Block modifications during blend preview.
        if (_blendState.IsActive && Configuration.AnimationEditor_ChainPlayback)
            return;

        // The editor pushes the undo entry itself on the first change.
        int meshIndex = _panel.SelectedMesh is null ? 0 : _panel.Model.Meshes.IndexOf(_panel.SelectedMesh);
        _editor.UpdateTransform(meshIndex,
            new System.Numerics.Vector3(TombLib.MathC.DegToRad((float)RotationX), TombLib.MathC.DegToRad((float)RotationY), TombLib.MathC.DegToRad((float)RotationZ)),
            new System.Numerics.Vector3((float)TranslationX, (float)TranslationY, (float)TranslationZ));
        _panel.Model.BuildAnimationPose(_editor.CurrentKeyFrame);
        _panel.Invalidate();
    }

    // ---- Bone / mesh selection ----

    partial void OnSelectedBoneItemChanged(MeshBoneItem? value)
    {
        if (!_allowUpdate || _panel is null || value is null) return;
        _panel.SelectedMesh = value.Index < 0 ? null : _panel.Model.Meshes[value.Index];
        UpdateTransformUI();
        _panel.Invalidate();
    }
}
