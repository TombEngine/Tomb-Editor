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

/// <summary>The interpolate, reverse and mirror tools and the import and export of an animation.</summary>
public partial class AnimationEditorWindowViewModel
{
    // ---- Interpolate / reverse / mirror ----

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
        Dialogs.ReloadStateChanges();
        Dialogs.ReloadAnimCommands();
        AnimationList.UpdateLabel();
        _timeline.Value = 0;
        AnimationList.Show(_editor.CurrentAnim);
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
