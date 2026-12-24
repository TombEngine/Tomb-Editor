#nullable enable

using CommunityToolkit.Mvvm.Input;
using LevelFileDialog = TombLib.WPF.Services.LevelFileDialog;
using Nickelony.Toolkit.MessageBox;
using NLog;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TombLib.Graphics;
using TombLib.Utils;
using TombLib.WPF.Dialogs;
using TombLib.Wad;
using TombLib.Wad.AnimationEditing;
using TombLib.WPF;
using WadTool.Features.Dialogs.AnimationFixer;
using WadTool.Features.Dialogs.ReplaceAnimCommands;
using WadTool.Operations;

namespace WadTool.Features.Dialogs.AnimEditor;

// Menu bar and timeline context menu operations.
public partial class AnimationEditorWindowViewModel
{
    private static readonly Logger _logger = LogManager.GetCurrentClassLogger();

    private bool CanUndo() => _undoPossible;

    private bool CanRedo() => _redoPossible;

    private bool CanSave() => !_context.IsSaved;

    // ---- Frames ----

    // ---- Resampling ----

    // ---- Fixing and anim commands ----

    // ---- Batch import and export ----

    [RelayCommand]
    private void BatchImport()
    {
        if (_editor.CurrentAnim is null)
            return;

        var path = LevelFileDialog.BrowseFolder(_context.Owner, null, null, "Specify folder for batch import", null);

        if (path is not null)
            ImportAnimations(path);
    }

    /// <summary>Imports the numbered animation files of a folder in place of the animations with these numbers.</summary>
    /// <param name="folder">The folder.</param>
    internal void ImportAnimations(string folder)
    {
        if (_editor.CurrentAnim is null)
            return;

        var (imported, errorCount) = _listEdits.Import(folder, Notifications, () => UserDialogs.Show(_context.Owner,
            "Batch contains animations with IDs spanning beyond existing animation count.\n" +
            "Fill missing slots with empty animations (Yes) or skip missing slots (No)?", "Missing animation slots detected",
            MessageBoxButtons.YesNo, MessageBoxIcon.Question) == MessageBoxOutcome.Yes);

        Dialogs.ReloadStateChanges();
        Dialogs.ReloadAnimCommands();

        if (errorCount > 0)
            _context.ShowPopup((imported.Count == 0 ? "No animations were imported.\n" : "Successfully imported " + imported.Count + " animations.\n") +
                errorCount + " animations were ignored. Check log file for details.", PopupType.Warning);
        else
            _context.ShowPopup(AnimationEditorContext.Localize("MsgImported", imported.Count), PopupType.Info);

        AnimationList.Rebuild();

        if (!imported.Contains(_editor.CurrentAnim.Index) || _timeline is null)
            return;

        AnimationList.Show(_editor.CurrentAnim);
        _timeline.Value = 0;
        _panel?.Invalidate();
    }

    [RelayCommand]
    private void BatchExportSelected() => BatchExport(AnimationList.Selection.Shown);

    [RelayCommand]
    private void BatchExportAll() => BatchExport(_editor.Animations);

    private void BatchExport(IEnumerable<AnimationNode> animations)
    {
        if (_editor.Animations.Count == 0)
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

                if (!WadAnimationFiles.WriteXml(_editor.GetSavedAnimation(animation), fileName))
                    throw new IOException("There was an error batch-exporting animation " + animation.WadAnimation.Name + ".");

                exportCount++;
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "Batch export of animation '{Name}' failed.", animation.WadAnimation.Name);
                errorCount++;
            }
        }

        if (errorCount > 0)
            _context.ShowPopup(AnimationEditorContext.Localize("MsgExportedWithErrors", exportCount, errorCount), PopupType.Warning);
        else
            _context.ShowPopup(AnimationEditorContext.Localize("MsgExported", exportCount), PopupType.Info);
    }

    // ---- Timeline context menu ----
}
