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

    [RelayCommand]
    private void InsertFramesAfterCurrent()
    {
        if (_timeline is null || _editor.CurrentAnim is null)
            return;

        var input = InputBox.Show(_context.Owner, "Add frames", "How many frames to add?", "1");

        if (input is null)
            return;

        if (!int.TryParse(input, out int framesCount) || framesCount <= 0)
        {
            _context.ShowPopup(AnimationEditorContext.Localize("MsgNumberGreaterThanOne"), PopupType.Error);
            return;
        }

        AddNewFrames(framesCount);
    }

    [RelayCommand]
    private void DeleteEveryNthFrame()
    {
        if (_timeline is null || _editor.CurrentAnim is null)
            return;

        var input = InputBox.Show(_context.Owner, "Delete every nth frame", "Enter number", "2");

        if (input is null)
            return;

        if (!int.TryParse(input, out int step) || step <= 1)
        {
            _context.ShowPopup(AnimationEditorContext.Localize("MsgNumberGreaterThanOne"), PopupType.Error);
            return;
        }

        _editor.UndoManager.PushAnimationChanged(_editor, _editor.CurrentAnim);
        _editor.CurrentAnim.EditKeyFrames(animation => KeyFrameEdits.DeleteEveryNth(animation, step));

        _context.IsSaved = false;
        RefreshAfterResample();
    }

    [RelayCommand]
    private void CalculateCurrentFrameBoundingBox()
    {
        if (_timeline is not null)
            CalculateKeyframeBoundingBox(_timeline.Value, false, true);
    }

    [RelayCommand]
    private void DeleteCurrentFrameBoundingBox()
    {
        if (_timeline is not null)
            CalculateKeyframeBoundingBox(_timeline.Value, true, true);
    }

    // ---- Resampling ----

    [RelayCommand]
    private void ResampleAnimation()
    {
        if (_editor.CurrentAnim is null)
            return;

        var input = InputBox.Show(_context.Owner, "Resample animation", "Enter resample multiplier (speed)", "2");

        if (input is null)
            return;

        if (!int.TryParse(input, out int multiplier) || multiplier <= 1)
        {
            _context.ShowPopup(AnimationEditorContext.Localize("MsgNumberGreaterThanOne"), PopupType.Error);
            return;
        }

        _editor.UndoManager.PushAnimationChanged(_editor, _editor.CurrentAnim);
        _editor.CurrentAnim.EditKeyFrames(animation => AnimationFrameLinks.MoveCommands(animation, KeyFrameEdits.Resample(animation, multiplier)));
        ReloadAnimCommandsWindow();
        RefreshAfterResample();
    }

    [RelayCommand]
    private void ResampleAnimationToFramerate()
    {
        if (_editor.CurrentAnim is null)
            return;

        if (_editor.CurrentAnim.WadAnimation.FrameRate < 2)
        {
            _context.ShowPopup(AnimationEditorContext.Localize("MsgAlreadyFramerateOne"), PopupType.Error);
            return;
        }

        _editor.UndoManager.PushAnimationChanged(_editor, _editor.CurrentAnim);
        _editor.CurrentAnim.EditKeyFrames(static animation => KeyFrameEdits.ResampleToGameFrames(animation));
        RefreshAfterResample();
    }

    private void RefreshAfterResample()
    {
        if (_timeline is null || _editor.CurrentAnim is null)
            return;

        _context.IsSaved = false;
        SelectAnimation(_editor.CurrentAnim);
        _timeline.Highlight();
    }

    // ---- Fixing and anim commands ----

    [RelayCommand]
    private void FixSelectedAnimations() => FixAnimations(AnimationFixScope.Selected);

    [RelayCommand]
    private void FixAllAnimations() => FixAnimations(AnimationFixScope.All);

    [RelayCommand]
    private void FixCurrentAnimation() => FixAnimations(AnimationFixScope.Current);

    private void FixAnimations(AnimationFixScope scope)
    {
        var animations = scope switch
        {
            AnimationFixScope.Current => _editor.CurrentAnim is null ? new List<AnimationNode>() : new List<AnimationNode> { _editor.CurrentAnim },
            AnimationFixScope.Selected => ListSelection.Shown,
            _ => _editor.Animations.ToList()
        };

        if (animations.Count == 0)
            return;

        var vm = new AnimationFixerWindowViewModel(_editor, animations);
        DialogHost.Show(vm, _context.Owner);

        if (vm.Outcome == AnimationFixerOutcome.NothingFixed)
        {
            _context.ShowPopup("No properties were selected or there was nothing to fix.\nNo changes were made.", PopupType.Info);
        }
        else if (vm.Outcome == AnimationFixerOutcome.Fixed)
        {
            var message = vm.ChangedAnimations.Length < 50 ? "Animations (" + vm.ChangedAnimations + ")" : "Multiple animations";
            _context.ShowPopup(message + " were fixed.\nPlease save your wad under new name and thoroughly test it.", PopupType.Warning);
            SelectAnimation(_editor.CurrentAnim);
        }
    }

    [RelayCommand]
    private void FindReplaceAnimCommands()
    {
        var vm = new ReplaceAnimCommandsWindowViewModel(_editor);
        DialogHost.Show(vm, _context.Owner);

        if (vm.EditingWasDone)
        {
            ReloadAnimCommandsWindow();
            _context.IsSaved = false;
        }

        _timeline?.Invalidate();
    }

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

        ReloadStateChangesWindow();
        ReloadAnimCommandsWindow();

        if (errorCount > 0)
            _context.ShowPopup((imported.Count == 0 ? "No animations were imported.\n" : "Successfully imported " + imported.Count + " animations.\n") +
                errorCount + " animations were ignored. Check log file for details.", PopupType.Warning);
        else
            _context.ShowPopup(AnimationEditorContext.Localize("MsgImported", imported.Count), PopupType.Info);

        RebuildAnimationsList();

        if (!imported.Contains(_editor.CurrentAnim.Index) || _timeline is null)
            return;

        SelectAnimation(_editor.CurrentAnim);
        _timeline.Value = 0;
        _panel?.Invalidate();
    }

    [RelayCommand]
    private void BatchExportSelected() => BatchExport(ListSelection.Shown);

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

    [RelayCommand]
    private void MarkIn() => MarkSelection(true);

    [RelayCommand]
    private void MarkOut() => MarkSelection(false);

    [RelayCommand]
    private void SelectAll() => SelectAllFrames();

    [RelayCommand]
    private void ClearSelection() => _timeline?.ResetSelection();

    [RelayCommand]
    private void CreateAnimCommand()
    {
        if (_timeline?.Animation is null)
            return;

        EditAnimCommands(new WadAnimCommand { Type = WadAnimCommandType.PlaySound, Parameter1 = (short)_timeline.FrameIndex });
    }

    [RelayCommand]
    private void CreateStateChange()
    {
        if (_timeline?.Animation is null)
            return;

        WadStateChange? stateChange = null;

        if (!_timeline.SelectionIsEmpty)
        {
            stateChange = new WadStateChange();
            stateChange.Dispatches.Add(new WadAnimDispatch
            {
                InFrame = (ushort)_timeline.SelectionStartFrameIndex,
                OutFrame = (ushort)_timeline.SelectionEndFrameIndex,
                NextAnimation = 0,
                NextLowFrame = 0
            });
        }

        EditStateChanges(stateChange);
    }
}
