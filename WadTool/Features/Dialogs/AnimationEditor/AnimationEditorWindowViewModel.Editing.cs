#nullable enable

using CommunityToolkit.Mvvm.Input;
using Nickelony.Toolkit.MessageBox;
using System;
using System.Collections.Generic;
using System.Linq;
using TombLib.Graphics;
using TombLib.Utils;
using TombLib.WPF.Dialogs;
using TombLib.Wad;
using TombLib.Wad.AnimationEditing;
using TombLib.WPF;
using WadTool.Features.Dialogs.AnimCommandsEditor;
using WadTool.Features.Dialogs.StateChangesEditor;

namespace WadTool.Features.Dialogs.AnimEditor;

/// <summary>Keyframe and animation editing operations.</summary>
public partial class AnimationEditorWindowViewModel
{
    // ---- Keyframe & animation operations ----

    [RelayCommand(CanExecute = nameof(CanUndo))]
    private void Undo() => _editor.UndoManager.Undo();
    [RelayCommand(CanExecute = nameof(CanRedo))]
    private void Redo() => _editor.UndoManager.Redo();
    [RelayCommand(CanExecute = nameof(CanSave))]
    private void Save()
    {
        _editor.SaveChanges();
        _context.IsSaved = true;
    }

    private void OnSavedChanged()
    {
        SaveCommand.NotifyCanExecuteChanged();
        ShowTitle();
    }

    private void ShowTitle()
        => Title = "Animation editor - " + _editor.Moveable.Id.ToString(_editor.Wad.GameVersion) + (_context.IsSaved ? "" : "*");

    // ---- Animation operations ----
}
