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
using WadTool.Services;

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

    /// <summary>Imports the numbered animation files of a folder in place of the animations with these numbers.</summary>
    /// <param name="folder">The folder.</param>
    internal void ImportFolder(string folder)
    {
        if (Editor.CurrentAnim is null)
            return;

        (IReadOnlyList<int> imported, int errorCount) = _edits.Import(folder, _context.Notifications, () => UserDialogs.Show(_context.Owner,
            "Batch contains animations with IDs spanning beyond existing animation count.\n" +
            "Fill missing slots with empty animations (Yes) or skip missing slots (No)?", "Missing animation slots detected",
            MessageBoxButtons.YesNo, MessageBoxIcon.Question) == MessageBoxOutcome.Yes);

        ReloadDialogs();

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
    private void ImportAnimation() => ImportAnimation(false);

    /// <summary>Takes only the key frames of a file, so that the current animation keeps its name, state, speeds, state changes, commands and links.</summary>
    [RelayCommand]
    private void ImportFrames() => ImportAnimation(true);

    private void ImportAnimation(bool framesOnly)
    {
        if (_context.TrackBar is not { } trackBar || Editor.CurrentAnim is null)
            return;

        string? path = LevelFileDialog.BrowseFile(_context.Owner, "Select a file with animations", BaseGeometryImporter.AnimationFileExtensions, false);

        if (path is null)
            return;

        // The files of animations have the parameters too, a model only the frames.
        string extension = Path.GetExtension(path).ToLowerInvariant();
        bool hasParameters = extension is ".anim" or ".trw";
        WadAnimation? animation;

        try
        {
            animation = extension switch
            {
                ".anim" => AnimationFilePrompts.ImportXml(_context.Notifications, path),
                ".trw" => WadAnimationFiles.ReadTrw(path, Editor.CurrentAnim.Index).Animation,
                _ => AnimationFilePrompts.ImportFromModel(_context.Configuration, _context.Notifications, _context.Owner, Editor.Moveable.Bones.Count, path)
            };
        }
        catch (Exception ex)
        {
            s_logger.Error(ex, "Unable to load animation from '{Path}'.", path);
            _context.ShowPopup(AnimationEditorContext.Localize("MsgLoadAnimationFailed", ex.Message), PopupType.Error);
            return;
        }

        if (animation is null)
            return;

        if (animation.Name == new WadAnimation().Name)
            animation.Name = Editor.CurrentAnim.WadAnimation.Name;

        if (animation.KeyFrames[0].Angles.Count != Editor.Moveable.Bones.Count)
        {
            _context.ShowPopup(AnimationEditorContext.Localize("MsgBoneCountMismatch"), PopupType.Error);
            return;
        }

        IReadOnlyList<string> notes = [];
        bool takesAll = hasParameters && !framesOnly;

        if (!takesAll)
        {
            try
            {
                WadAnimationImport.RequireLength(Editor.CurrentAnim.WadAnimation, animation, hasParameters);
            }
            catch (ArgumentException exception)
            {
                _context.ShowPopup(exception.Message, PopupType.Error);
                return;
            }
        }

        if (takesAll)
        {
            Editor.CheckAnimationIntegrity(animation);
            Editor.UndoManager.PushAnimationChanged(Editor, Editor.CurrentAnim);
            Editor.CurrentAnim.WadAnimation = animation;
            Editor.CurrentAnim.DirectXAnimation = Animation.FromWad2(Editor.Moveable.Bones, animation);
        }
        else
        {
            notes = _edits.ImportFrames(Editor.CurrentAnim, animation, hasParameters);
        }

        ReloadDialogs();
        _list.UpdateLabel();
        trackBar.Value = 0;
        _list.Show(Editor.CurrentAnim);

        if (notes.Count > 0)
            _context.ShowPopup(string.Join("\n", notes), PopupType.Info);
    }

    [RelayCommand]
    private void ExportAnimation()
    {
        if (Editor.CurrentAnim is null)
            return;

        string? path = LevelFileDialog.BrowseFile(_context.Owner, "Specify file to save animation", [new FileFormat("TombEditor XML", "anim")], true);

        if (path is not null && !WadAnimationFiles.WriteXml(Editor.GetSavedAnimation(Editor.CurrentAnim), path))
            _context.ShowPopup(AnimationEditorContext.Localize("MsgExportXmlFailed"), PopupType.Error);
    }

    /// <summary>Writes the model with the selected or all animations, with the edits that are not saved yet, to a 3D file.</summary>
    [RelayCommand]
    private void ExportModel()
    {
        var saved = Editor.Animations.ToDictionary(static node => node, Editor.GetSavedAnimation);
        var moveable = new WadMoveable(Editor.Moveable.Id) { Skin = Editor.Moveable.Skin };

        moveable.Bones.AddRange(Editor.Moveable.Bones);
        moveable.Animations.AddRange(Editor.Animations.Select(node => saved[node]));

        ModelFilePrompts.Export(Editor.Wad, moveable, [.. _list.Selection.Shown.Select(node => saved[node])], _context.Configuration, _context.Notifications, _context.Owner);
    }

    [RelayCommand]
    private void BatchImport()
    {
        if (Editor.CurrentAnim is not null && LevelFileDialog.BrowseFolder(_context.Owner, null, null, "Specify folder for batch import", null) is { } folder)
            ImportFolder(folder);
    }

    [RelayCommand]
    private void BatchExportSelected() => ExportToFolder(_list.Selection.Shown);

    [RelayCommand]
    private void BatchExportAll() => ExportToFolder(Editor.Animations);

    private void ExportToFolder(IReadOnlyList<AnimationNode> animations)
    {
        if (Editor.Animations.Count == 0)
        {
            _context.ShowPopup(AnimationEditorContext.Localize("MsgNoAnimationsToExport"), PopupType.Error);
            return;
        }

        if (LevelFileDialog.BrowseFolder(_context.Owner, null, null, "Specify folder to save animations", null) is not { } folder)
            return;

        int exportCount = 0;
        int errorCount = 0;

        foreach (AnimationNode animation in animations)
        {
            try
            {
                string fileName = Path.Combine(folder, WadAnimationFiles.GetExportName(animation.Index, animation.WadAnimation.Name));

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

    private void ReloadDialogs()
    {
        _dialogs.ReloadStateChanges();
        _dialogs.ReloadAnimCommands();
    }
}
