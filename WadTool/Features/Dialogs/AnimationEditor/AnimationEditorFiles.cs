#nullable enable

using CommunityToolkit.Mvvm.Input;
using LevelFileDialog = TombLib.WPF.Services.LevelFileDialog;
using Nickelony.Toolkit.MessageBox;
using NLog;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TombLib.GeometryIO;
using TombLib.Graphics;
using TombLib.Utils;
using TombLib.Wad;
using TombLib.WPF;
using WadTool.Operations;

namespace WadTool.Features.Dialogs.AnimEditor;

/// <summary>The import and the export of animations: the current one from and to a file, or many of them from and to a folder.</summary>
public sealed partial class AnimationEditorFiles
{
    private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

    private readonly AnimationEditorContext _context;
    private readonly AnimationEditorList _list;
    private readonly AnimationListEdits _edits;
    private readonly AnimationEditorDialogs _dialogs;

    /// <summary>Initializes the import and the export of an editor.</summary>
    /// <param name="context">What the parts of the editor share.</param>
    /// <param name="list">The animation list.</param>
    /// <param name="edits">The changes of the animations.</param>
    /// <param name="dialogs">The windows that show copies of what an import changes.</param>
    internal AnimationEditorFiles(AnimationEditorContext context, AnimationEditorList list, AnimationListEdits edits, AnimationEditorDialogs dialogs)
    {
        _context = context;
        _list = list;
        _edits = edits;
        _dialogs = dialogs;
    }

    private AnimationEditor Editor => _context.Editor;

    [RelayCommand]
    private void ImportAnimation()
    {
        if (_context.TrackBar is not { } trackBar || Editor.CurrentAnim is null) return;
        string? path = LevelFileDialog.BrowseFile(_context.Owner, "Select a file with animations", BaseGeometryImporter.AnimationFileExtensions, false);
        if (path is null) return;

        WadAnimation? animation;
        bool containsMetadata = false;
        try
        {
            if (Path.GetExtension(path) == ".anim") { containsMetadata = true; animation = AnimationFilePrompts.ImportXml(_context.Notifications, path); }
            else if (Path.GetExtension(path) == ".trw") { containsMetadata = true; animation = WadAnimationFiles.ReadTrw(path, Editor.CurrentAnim.Index); }
            else animation = AnimationFilePrompts.ImportFromModel(_context.Configuration, _context.Notifications, _context.Owner, Editor.Moveable.Bones.Count, path);
        }
        catch (Exception ex)
        {
            s_logger.Error(ex, "Unable to load animation from '{Path}'.", path);
            _context.ShowPopup(AnimationEditorContext.Localize("MsgLoadAnimationFailed", ex.Message), PopupType.Error);
            return;
        }

        if (animation is null) return;
        if (animation.Name == new WadAnimation().Name) animation.Name = Editor.CurrentAnim.WadAnimation.Name;
        if (animation.KeyFrames[0].Angles.Count != Editor.Moveable.Bones.Count)
        { _context.ShowPopup(AnimationEditorContext.Localize("MsgBoneCountMismatch"), PopupType.Error); return; }

        Editor.CheckAnimationIntegrity(animation);
        Editor.UndoManager.PushAnimationChanged(Editor, Editor.CurrentAnim);

        if (containsMetadata)
            Editor.CurrentAnim.WadAnimation = animation;
        else
        {
            Editor.CurrentAnim.WadAnimation.KeyFrames.Clear();
            Editor.CurrentAnim.WadAnimation.KeyFrames.AddRange(animation.KeyFrames);
            Editor.CurrentAnim.WadAnimation.EndFrame = animation.EndFrame;
        }

        Editor.CurrentAnim.DirectXAnimation = Animation.FromWad2(Editor.Moveable.Bones, animation);
        _dialogs.ReloadStateChanges();
        _dialogs.ReloadAnimCommands();
        _list.UpdateLabel();
        trackBar.Value = 0;
        _list.Show(Editor.CurrentAnim);
        _context.Panel?.Invalidate();
    }

    [RelayCommand]
    private void ExportAnimation()
    {
        if (Editor.CurrentAnim is null) return;
        string? path = LevelFileDialog.BrowseFile(_context.Owner, "Specify file to save animation",
            new List<FileFormat> { new FileFormat("TombEditor XML", "anim") }, true);
        if (path is null) return;

        var animationToSave = Editor.GetSavedAnimation(Editor.CurrentAnim);
        if (!WadAnimationFiles.WriteXml(animationToSave, path))
            _context.ShowPopup(AnimationEditorContext.Localize("MsgExportXmlFailed"), PopupType.Error);
    }

    [RelayCommand]
    private void BatchImport()
    {
        if (Editor.CurrentAnim is null)
            return;

        var path = LevelFileDialog.BrowseFolder(_context.Owner, null, null, "Specify folder for batch import", null);

        if (path is not null)
            ImportFolder(path);
    }

    /// <summary>Imports the numbered animation files of a folder in place of the animations with these numbers.</summary>
    /// <param name="folder">The folder.</param>
    internal void ImportFolder(string folder)
    {
        if (Editor.CurrentAnim is null)
            return;

        var (imported, errorCount) = _edits.Import(folder, _context.Notifications, () => UserDialogs.Show(_context.Owner,
            "Batch contains animations with IDs spanning beyond existing animation count.\n" +
            "Fill missing slots with empty animations (Yes) or skip missing slots (No)?", "Missing animation slots detected",
            MessageBoxButtons.YesNo, MessageBoxIcon.Question) == MessageBoxOutcome.Yes);

        _dialogs.ReloadStateChanges();
        _dialogs.ReloadAnimCommands();

        if (errorCount > 0)
            _context.ShowPopup((imported.Count == 0 ? "No animations were imported.\n" : "Successfully imported " + imported.Count + " animations.\n") +
                errorCount + " animations were ignored. Check log file for details.", PopupType.Warning);
        else
            _context.ShowPopup(AnimationEditorContext.Localize("MsgImported", imported.Count), PopupType.Info);

        _list.Rebuild();

        if (!imported.Contains(Editor.CurrentAnim.Index) || _context.TrackBar is not { } trackBar)
            return;

        _list.Show(Editor.CurrentAnim);
        trackBar.Value = 0;
        _context.Panel?.Invalidate();
    }

    [RelayCommand]
    private void BatchExportSelected() => ExportToFolder(_list.Selection.Shown);

    [RelayCommand]
    private void BatchExportAll() => ExportToFolder(Editor.Animations);

    private void ExportToFolder(IEnumerable<AnimationNode> animations)
    {
        if (Editor.Animations.Count == 0)
        {
            _context.ShowPopup(AnimationEditorContext.Localize("MsgNoAnimationsToExport"), PopupType.Error);
            return;
        }

        var path = LevelFileDialog.BrowseFolder(_context.Owner, null, null, "Specify folder to save animations", null);

        if (path is null)
            return;

        var exportCount = 0;
        var errorCount = 0;

        foreach (var animation in animations.ToList())
        {
            try
            {
                var fileName = Path.Combine(path, WadAnimationFiles.GetExportName(animation.Index, animation.WadAnimation.Name));

                if (!WadAnimationFiles.WriteXml(Editor.GetSavedAnimation(animation), fileName))
                    throw new IOException("There was an error batch-exporting animation " + animation.WadAnimation.Name + ".");

                exportCount++;
            }
            catch (Exception ex)
            {
                s_logger.Error(ex, "Batch export of animation '{Name}' failed.", animation.WadAnimation.Name);
                errorCount++;
            }
        }

        if (errorCount > 0)
            _context.ShowPopup(AnimationEditorContext.Localize("MsgExportedWithErrors", exportCount, errorCount), PopupType.Warning);
        else
            _context.ShowPopup(AnimationEditorContext.Localize("MsgExported", exportCount), PopupType.Info);
    }
}
