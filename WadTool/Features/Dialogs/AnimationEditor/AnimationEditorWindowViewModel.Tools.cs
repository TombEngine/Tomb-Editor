#nullable enable

using CommunityToolkit.Mvvm.Input;
using LevelFileDialog = TombLib.WPF.Services.LevelFileDialog;
using System;
using System.IO;
using TombLib.GeometryIO;
using TombLib.Graphics;
using TombLib.Utils;
using TombLib.Wad;
using TombLib.Wad.AnimationEditing;
using TombLib.WPF;
using WadTool.Operations;

namespace WadTool.Features.Dialogs.AnimEditor;

/// <summary>The interpolate, reverse and mirror tools, the import and export of an animation, and the view toggles.</summary>
public partial class AnimationEditorWindowViewModel
{
    // ---- View / config toggles ----

    partial void OnScrollGridChanged(bool value) => Configuration.AnimationEditor_ScrollGrid = value;
    partial void OnRestoreGridHeightChanged(bool value) => Configuration.AnimationEditor_RecoverGridAfterPositionChange = value;
    partial void OnSmoothAnimationChanged(bool value) => Configuration.AnimationEditor_SmoothAnimation = value;
    partial void OnShowGizmoChanged(bool value) { Configuration.AnimationEditor_ShowGizmo = value; _panel?.Invalidate(); }
    partial void OnShowGridChanged(bool value) { Configuration.AnimationEditor_ShowGrid = value; _panel?.Invalidate(); }
    partial void OnShowCollisionBoxChanged(bool value) { Configuration.AnimationEditor_ShowCollisionBox = value; _panel?.Invalidate(); }
    partial void OnShowSkinChanged(bool value) { Configuration.AnimationEditor_ShowSkin = value; _panel?.Invalidate(); }

    // ---- Interpolate / reverse / mirror ----

    [RelayCommand]
    private void Interpolate()
    {
        if (_timeline is null || !ValidAndSelected()) return;

        int numFrames;
        var selection = TombLib.MathC.Clamp(_timeline.Selection.Y - _timeline.Selection.X - 1, 0, int.MaxValue).ToString();
        string? input = InputBox.Show(_context.Owner, "Interpolation", "Enter number of interpolated frames:", selection);
        if (input is null) return;
        if (!int.TryParse(input, out numFrames)) numFrames = 3;

        _editor.UndoManager.PushAnimationChanged(_editor, _editor.CurrentAnim);
        int start = _timeline.Selection.X;
        int end = (_timeline.SelectionSize == 1 && _timeline.Selection.Y == _timeline.Maximum) ? _timeline.Minimum : _timeline.Selection.Y;
        InterpolateFrames(start, end, Math.Max(numFrames, 0));
    }

    private void InterpolateFrames(int frameIndex1, int frameIndex2, int numFrames)
    {
        if (_timeline is null || _panel is null) return;

        _editor.CurrentAnim.EditKeyFrames(animation => KeyFrameEdits.Interpolate(animation, frameIndex1, frameIndex2, numFrames));

        OnKeyframesListChanged();
        _timeline.Highlight(frameIndex1, frameIndex1 + numFrames + 1);
        _timeline.ResetSelection();
        _timeline.Value = frameIndex1 + numFrames + 1;
        _context.ShowPopup(AnimationEditorContext.Localize("MsgInterpolated", numFrames, frameIndex1, frameIndex2), PopupType.Info);
    }

    [RelayCommand]
    private void Reverse()
    {
        if (_timeline is null || _panel is null || !_editor.ValidAnimationAndFrames) return;
        _editor.UndoManager.PushAnimationChanged(_editor, _editor.CurrentAnim);

        int start = 0, end = _editor.CurrentAnim.DirectXAnimation.KeyFrames.Count - 1;
        if (!_editor.SelectionIsEmpty) { start = _editor.Selection.X; end = _editor.Selection.Y; }

        _editor.CurrentAnim.EditKeyFrames(animation => AnimationFrameLinks.MoveCommands(animation, KeyFrameEdits.Reverse(animation, start, end)));
        ReloadAnimCommandsWindow();

        _timeline.Highlight(start, end);
        SelectFrame();
        UpdateTransformUI();
    }

    [RelayCommand]
    private void Mirror()
    {
        if (_timeline is null || _panel is null || !_editor.ValidAnimationAndFrames) return;

        int start = 0, end = _editor.CurrentAnim.DirectXAnimation.KeyFrames.Count - 1;
        if (!_editor.SelectionIsEmpty) { start = _editor.Selection.X; end = _editor.Selection.Y; }

        _editor.CurrentAnim.StoreKeyFrames();
        bool flipZ = KeyFrameEdits.MirrorFlipsDepth(_editor.CurrentAnim.WadAnimation.KeyFrames);

        var bonePairs = _panel.Model.GetBonePairs(flipZ);
        if (bonePairs is null || bonePairs.Count == 0) { _context.ShowPopup(AnimationEditorContext.Localize("MsgNoBonesMirror"), PopupType.Error); return; }
        if (flipZ) _context.ShowPopup(AnimationEditorContext.Localize("MsgBrokenIdentityRotation"), PopupType.Warning);

        _editor.UndoManager.PushAnimationChanged(_editor, _editor.CurrentAnim);

        _editor.CurrentAnim.EditKeyFrames(animation => KeyFrameEdits.Mirror(animation, bonePairs, start, end));

        // HACK: bounce undo so bounding box and translation update correctly.
        _editor.UndoManager.Undo();
        _editor.UndoManager.Redo();

        if (!flipZ && _editor.Moveable.Id.TypeId != 0 && _editor.Moveable.Meshes.Count > 3)
            _context.ShowPopup("Animation mirroring may fail on certain non-Lara models.\nPlease check animation integrity.", PopupType.Info);

        _timeline.Highlight(start, end);
        SelectFrame();
        UpdateTransformUI();
    }

    // ---- Import / export ----

    [RelayCommand]
    private void ImportAnimation()
    {
        if (_panel is null || _editor.CurrentAnim is null) return;
        string? path = LevelFileDialog.BrowseFile(_context.Owner, "Select a file with animations", BaseGeometryImporter.AnimationFileExtensions, false);
        if (path is null) return;

        WadAnimation? animation;
        bool containsMetadata = false;
        try
        {
            if (Path.GetExtension(path) == ".anim") { containsMetadata = true; animation = AnimationFilePrompts.ImportXml(Notifications, path); }
            else if (Path.GetExtension(path) == ".trw") { containsMetadata = true; animation = WadAnimationFiles.ReadTrw(path, _editor.CurrentAnim.Index); }
            else animation = AnimationFilePrompts.ImportFromModel(Configuration, Notifications, _context.Owner, _editor.Moveable.Bones.Count, path);
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Unable to load animation from '{Path}'.", path);
            _context.ShowPopup(AnimationEditorContext.Localize("MsgLoadAnimationFailed", ex.Message), PopupType.Error);
            return;
        }

        if (animation is null) return;
        if (animation.Name == new WadAnimation().Name) animation.Name = _editor.CurrentAnim.WadAnimation.Name;
        if (animation.KeyFrames[0].Angles.Count != _editor.Moveable.Bones.Count)
        { _context.ShowPopup(AnimationEditorContext.Localize("MsgBoneCountMismatch"), PopupType.Error); return; }

        _editor.CheckAnimationIntegrity(animation);
        _editor.UndoManager.PushAnimationChanged(_editor, _editor.CurrentAnim);

        if (containsMetadata)
            _editor.CurrentAnim.WadAnimation = animation;
        else
        {
            _editor.CurrentAnim.WadAnimation.KeyFrames.Clear();
            _editor.CurrentAnim.WadAnimation.KeyFrames.AddRange(animation.KeyFrames);
            _editor.CurrentAnim.WadAnimation.EndFrame = animation.EndFrame;
        }

        _editor.CurrentAnim.DirectXAnimation = Animation.FromWad2(_editor.Moveable.Bones, animation);
        ReloadStateChangesWindow();
        ReloadAnimCommandsWindow();
        if (SelectedAnim is not null) SelectedAnim.Label = "(" + _editor.CurrentAnim.Index + ") " + _editor.CurrentAnim.WadAnimation.Name;
        _timeline.Value = 0;
        SelectAnimation(_editor.CurrentAnim);
        _panel?.Invalidate();
    }

    [RelayCommand]
    private void ExportAnimation()
    {
        if (_editor.CurrentAnim is null) return;
        string? path = LevelFileDialog.BrowseFile(_context.Owner, "Specify file to save animation",
            new System.Collections.Generic.List<FileFormat> { new FileFormat("TombEditor XML", "anim") }, true);
        if (path is null) return;

        var animationToSave = _editor.GetSavedAnimation(_editor.CurrentAnim);
        if (!WadAnimationFiles.WriteXml(animationToSave, path))
            _context.ShowPopup(AnimationEditorContext.Localize("MsgExportXmlFailed"), PopupType.Error);
    }
}
