#nullable enable

using CommunityToolkit.Mvvm.Input;
using System.Collections.Generic;
using TombLib.Graphics;
using TombLib.Utils;
using TombLib.Wad;
using TombLib.WPF.Dialogs;
using WadTool.Editors;
using WadTool.Features.Dialogs.AnimationFixer;
using WadTool.Features.Dialogs.AnimCommandsEditor;
using WadTool.Features.Dialogs.ReplaceAnimCommands;
using WadTool.Features.Dialogs.StateChangesEditor;

namespace WadTool.Features.Dialogs.AnimEditor;

/// <summary>The windows that the animation editor opens on its animations: the commands and the state changes of the current one, which stay open and follow it, and the fixer and the replacing of commands.</summary>
public sealed partial class AnimationEditorDialogs
{
    private readonly AnimationEditorContext _context;
    private readonly AnimationEditorList _list;
    private readonly EditorToolWindows _toolWindows;

    /// <summary>Initializes the windows of an editor.</summary>
    /// <param name="context">What the parts of the editor share.</param>
    /// <param name="list">The animation list, whose selection the fixer repairs.</param>
    /// <param name="toolWindows">The tool windows of the editor session.</param>
    internal AnimationEditorDialogs(AnimationEditorContext context, AnimationEditorList list, EditorToolWindows toolWindows)
    {
        _context = context;
        _list = list;
        _toolWindows = toolWindows;
    }

    private AnimationEditor Editor => _context.Editor;

    /// <summary>Opens the anim commands editor, optionally selecting the given command.</summary>
    /// <param name="command">The command, which is added when the animation does not have it yet, or <see langword="null"/>.</param>
    public void EditAnimCommands(WadAnimCommand? command)
    {
        if (Editor.CurrentAnim is null)
            return;

        // The window is modeless and follows the current animation live, so reuse an open one.
        if (_toolWindows.Find<AnimCommandsEditorWindowViewModel>() is { } open && _toolWindows.Activate(open))
        {
            open.SelectCommandOrAdd(command);
            return;
        }

        _toolWindows.Show(new AnimCommandsEditorWindowViewModel(Editor, Editor.CurrentAnim, command), _context.Owner);
    }

    /// <summary>
    /// Reads the open window of the state changes again after the editor changed them. It holds copies, which it would write back over the change.
    /// </summary>
    internal void ReloadStateChanges() => _toolWindows.Find<StateChangesEditorWindowViewModel>()?.Reload();

    /// <summary>Reads the open window of the commands again after the editor changed them, for the same reason.</summary>
    internal void ReloadAnimCommands() => _toolWindows.Find<AnimCommandsEditorWindowViewModel>()?.Reload();

    [RelayCommand]
    private void EditAnimCommands() => EditAnimCommands(null);

    [RelayCommand]
    private void EditStateChanges() => EditStateChanges(null);

    private void EditStateChanges(WadStateChange? newStateChange)
    {
        if (Editor.CurrentAnim is null)
            return;

        if (_toolWindows.Find<StateChangesEditorWindowViewModel>() is { } open && _toolWindows.Activate(open))
            return;

        _toolWindows.Show(new StateChangesEditorWindowViewModel(Editor, Editor.CurrentAnim, newStateChange), _context.Owner);
    }

    [RelayCommand]
    private void CreateAnimCommand()
    {
        if (_context.TrackBar is not { Animation: not null } trackBar)
            return;

        EditAnimCommands(new WadAnimCommand { Type = WadAnimCommandType.PlaySound, Parameter1 = (short)trackBar.FrameIndex });
    }

    [RelayCommand]
    private void CreateStateChange()
    {
        if (_context.TrackBar is not { Animation: not null } trackBar)
            return;

        WadStateChange? stateChange = null;

        if (!trackBar.SelectionIsEmpty)
        {
            stateChange = new WadStateChange();
            stateChange.Dispatches.Add(new WadAnimDispatch
            {
                InFrame = (ushort)trackBar.SelectionStartFrameIndex,
                OutFrame = (ushort)trackBar.SelectionEndFrameIndex,
                NextAnimation = 0,
                NextLowFrame = 0
            });
        }

        EditStateChanges(stateChange);
    }

    [RelayCommand]
    private void FixCurrentAnimation() => Fix(Editor.CurrentAnim is null ? [] : [Editor.CurrentAnim]);

    [RelayCommand]
    private void FixSelectedAnimations() => Fix(_list.Selection.Shown);

    [RelayCommand]
    private void FixAllAnimations() => Fix([.. Editor.Animations]);

    private void Fix(List<AnimationNode> animations)
    {
        if (animations.Count == 0)
            return;

        var fixer = new AnimationFixerWindowViewModel(Editor, animations);
        DialogHost.Show(fixer, _context.Owner);

        if (fixer.Outcome == AnimationFixerOutcome.NothingFixed)
        {
            _context.ShowPopup("No properties were selected or there was nothing to fix.\nNo changes were made.", PopupType.Info);
        }
        else if (fixer.Outcome == AnimationFixerOutcome.Fixed)
        {
            string message = fixer.ChangedAnimations.Length < 50 ? "Animations (" + fixer.ChangedAnimations + ")" : "Multiple animations";

            _context.ShowPopup(message + " were fixed.\nPlease save your wad under new name and thoroughly test it.", PopupType.Warning);
            _list.Show(Editor.CurrentAnim);
        }
    }

    [RelayCommand]
    private void FindReplaceAnimCommands()
    {
        var replace = new ReplaceAnimCommandsWindowViewModel(Editor);
        DialogHost.Show(replace, _context.Owner);

        if (replace.EditingWasDone)
        {
            ReloadAnimCommands();
            _context.IsSaved = false;
        }

        _context.TrackBar?.Invalidate();
    }
}
