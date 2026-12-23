#nullable enable

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using Nickelony.Toolkit.MessageBox;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using TombLib.Graphics;
using TombLib.Services;
using TombLib.Wad;
using TombLib.WPF;
using TombLib.WPF.Dialogs;
using WadTool.Editors;

namespace WadTool.Features.Dialogs.AnimCommandsEditor;

/// <summary>
/// Edits the anim commands of one animation as a flat row list with a live preview: the animation's
/// command list is kept in sync with the grid on every change (sending <see cref="AnimCommandsPreviewedMessage"/>),
/// a backup is taken on open and restored on Cancel, and OK/Apply commit through the undo manager.
/// </summary>
public partial class AnimCommandsEditorWindowViewModel : DialogViewModel
{
    private readonly AnimationEditor _editor;
    private AnimationNode _animation;
    private List<WadAnimCommand> _backupCommands = new();
    private bool _initializing;
    private bool _closed;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(DeleteCommand))]
    [NotifyCanExecuteChangedFor(nameof(MoveUpCommand))]
    [NotifyCanExecuteChangedFor(nameof(MoveDownCommand))]
    [NotifyCanExecuteChangedFor(nameof(CopyCommand))]
    [NotifyCanExecuteChangedFor(nameof(CopyToAllCommand))]
    private AnimCommandRow? _selectedRow;

    public ObservableCollection<AnimCommandRow> Rows { get; } = new();

    /// <summary>Exposed so the window can initialize the WPF <c>AnimCommandEditor</c>.</summary>
    public AnimationEditor Editor => _editor;

    /// <summary>Gets the configuration, which the window keeps its placement in.</summary>
    public Configuration Configuration => _editor.Configuration;

    /// <summary>Raised when the selected row changes; the window pushes the command into the hosted editor.</summary>
    public event Action<WadAnimCommand?>? SelectedCommandChanged;

    /// <summary>Raised before the changes are compared with the saved commands; the window takes over the number that is still being typed.</summary>
    public event Action? CommitRequested;

    private bool HasChanges => !_animation.WadAnimation.AnimCommands.SequenceEqual(_backupCommands);

    public AnimCommandsEditorWindowViewModel(AnimationEditor editor, AnimationNode animation,
        WadAnimCommand? commandToSelect = null)
    {
        _editor = editor;
        Initialize(animation);

        _editor.Messenger.Register<AnimCommandsEditorWindowViewModel, CurrentAnimationChangedMessage>(this, static (vm, message) => vm.OnCurrentAnimationChanged(message));
        _editor.Messenger.Register<AnimCommandsEditorWindowViewModel, AnimationChangedMessage>(this, static (vm, message) => vm.OnAnimationChanged(message));

        if (commandToSelect is not null)
            SelectCommand(commandToSelect);
    }

    /// <summary>Stops following the messenger of the editor; called by the window on <c>Closed</c>.</summary>
    public void Detach()
    {
        _closed = true;
        _editor.Messenger.UnregisterAll(this);
    }

    /// <summary>Reads the commands of the animation again, after the editor changed them itself. What the window previews then stays.</summary>
    public void Reload()
        => Initialize(_animation);

    private void Initialize(AnimationNode animation)
    {
        if (_initializing)
            return;

        _initializing = true;

        _animation = animation;

        // Deep-copy the current commands as a restore point, then wrap the
        // live command instances so edits and the 3D preview stay in sync.
        _backupCommands = animation.WadAnimation.AnimCommands.Select(ac => ac.Clone()).ToList();

        Rows.Clear();
        foreach (var ac in animation.WadAnimation.AnimCommands)
            Rows.Add(new AnimCommandRow(ac));

        _initializing = false;

        SelectedRow = Rows.FirstOrDefault();
    }

    private void OnCurrentAnimationChanged(CurrentAnimationChangedMessage message)
    {
        if (_closed || message.Current == _animation)
            return;

        ApplyAnimCommands(_backupCommands);
        Initialize(message.Current);
    }

    private void OnAnimationChanged(AnimationChangedMessage message)
    {
        if (!_closed && message.Animation == _animation && message.Focus)
            Initialize(message.Animation);
    }

    private bool HasSelection() => SelectedRow is not null;

    partial void OnSelectedRowChanged(AnimCommandRow? value)
        => SelectedCommandChanged?.Invoke(value?.Command);

    /// <summary>Called by the window when the hosted editor edited the selected command in place.</summary>
    public void OnCommandEditedFromControl(WadAnimCommand command)
    {
        AnimCommandRow? row = Rows.FirstOrDefault(r => ReferenceEquals(r.Command, command)) ?? SelectedRow;
        if (row is null)
            return;

        row.RefreshDescription();
        SyncToAnimation();
    }

    [RelayCommand]
    private void AddRow()
    {
        var row = new AnimCommandRow(new WadAnimCommand { Type = WadAnimCommandType.SetPosition });
        Rows.Add(row);
        SelectedRow = row;
        SyncToAnimation();
    }

    [RelayCommand(CanExecute = nameof(HasSelection))]
    private void Delete()
    {
        if (SelectedRow is null)
            return;

        int index = Rows.IndexOf(SelectedRow);
        Rows.Remove(SelectedRow);
        SelectedRow = Rows.Count == 0 ? null : Rows[Math.Min(index, Rows.Count - 1)];
        SyncToAnimation();
    }

    [RelayCommand(CanExecute = nameof(HasSelection))]
    private void MoveUp() => Move(down: false);

    [RelayCommand(CanExecute = nameof(HasSelection))]
    private void MoveDown() => Move(down: true);

    private void Move(bool down)
    {
        if (SelectedRow is null)
            return;

        int index = Rows.IndexOf(SelectedRow);
        int target = down ? index + 1 : index - 1;

        if (target < 0 || target > Rows.Count - 1)
            return;

        Rows.Move(index, target);
        SyncToAnimation();
    }

    [RelayCommand(CanExecute = nameof(HasSelection))]
    private void Copy()
    {
        if (SelectedRow is null)
            return;

        int index = Rows.IndexOf(SelectedRow);
        Rows.Insert(index + 1, new AnimCommandRow(SelectedRow.Command.Clone()));
        SyncToAnimation();
    }

    [RelayCommand(CanExecute = nameof(HasSelection))]
    private void CopyToAll()
    {
        if (_editor.SelectionIsEmpty || SelectedRow is null)
            return;

        int index = Rows.IndexOf(SelectedRow);

        for (int i = (int)(_editor.Selection.Y * _animation.WadAnimation.FrameRate);
                 i >= (int)(_editor.Selection.X * _animation.WadAnimation.FrameRate); i--)
        {
            WadAnimCommand source = Rows[index].Command;

            // Don't create copy if animcommand isn't frame-based or there's already the same one within the selection area.
            if (source.FrameBased && source.Parameter1 == i)
                continue;

            var cmdCopy = source.Clone();

            // Change frame number
            if (source.FrameBased)
                cmdCopy.Parameter1 = (short)i;

            Rows.Insert(index + 1, new AnimCommandRow(cmdCopy));
        }

        SyncToAnimation();
    }

    [RelayCommand]
    private void Confirm()
    {
        ApplyChanges();
        RequestClose(true);
    }

    [RelayCommand]
    private void Cancel()
    {
        DiscardChanges();
        RequestClose(false);
    }

    [RelayCommand]
    private void Apply()
    {
        ApplyChanges();
        Initialize(_animation);
    }

    /// <summary>Asks about changed commands when the user closes the window, and returns false to keep it open. The commands that are not saved go back when it has closed.</summary>
    public override bool CanClose()
    {
        if (DialogResult is null)
            CommitRequested?.Invoke();

        if (DialogResult == true || !HasChanges)
            return true;

        var answer = UserDialogs.Show(Owner, AppLocalization.Instance["WadTool.AnimCommandsEditor.MsgUnsavedChanges"],
            "Confirm", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);

        if (answer is not (MessageBoxOutcome.Yes or MessageBoxOutcome.No))
            return false;

        if (answer == MessageBoxOutcome.Yes)
            ApplyChanges();

        RecordResult(answer == MessageBoxOutcome.Yes);

        return true;
    }

    /// <summary>Asks about changed commands before the editor closes, and closes the window with the answer. A window without changes stays open, because the editor can still stay open itself.</summary>
    /// <returns><see langword="false"/> when the user wants to go on editing.</returns>
    public bool TryClose()
    {
        CommitRequested?.Invoke();

        if (!HasChanges)
            return true;

        if (!CanClose())
            return false;

        RevertIfNotConfirmed();
        RequestClose(DialogResult == true);

        return true;
    }

    /// <summary>Saves changed commands without a question, for an editor that closes with OK.</summary>
    public void Accept()
    {
        CommitRequested?.Invoke();

        if (!HasChanges)
            return;

        ApplyChanges();
        RecordResult(true);
    }

    /// <summary>Restores the backup if the window is closed without confirming.</summary>
    public void RevertIfNotConfirmed()
    {
        if (DialogResult != true)
            DiscardChanges();
    }

    private void ApplyChanges()
    {
        // Bounce to old animcommands for undo.
        var newCommands = Rows.Select(r => r.Command).ToList();
        ApplyAnimCommands(_backupCommands);

        // The window still shows the last animation after it was deleted. The undo step of the deletion has it as it was.
        if (!_editor.Animations.Contains(_animation))
            return;

        _editor.UndoManager.PushAnimationChanged(_editor, _animation);

        ApplyAnimCommands(newCommands);
        _editor.Messenger.Send(new AnimationChangedMessage(_animation, false));
    }

    // Takes the live preview back. The animation is then as it was, so the editor redraws it and does not mark it changed; a list that the preview did not change is left alone.
    private void DiscardChanges()
    {
        if (!HasChanges)
            return;

        ApplyAnimCommands(_backupCommands);
        _editor.Messenger.Send(new AnimCommandsPreviewedMessage());
    }

    private void ApplyAnimCommands(List<WadAnimCommand> newCommands)
    {
        _animation.WadAnimation.AnimCommands.Clear();
        _animation.WadAnimation.AnimCommands.AddRange(newCommands);
    }

    /// <summary>
    /// Live preview: pushes the current grid order into the animation and
    /// notifies the editor so the 3D preview updates as commands are added/moved/edited.
    /// </summary>
    private void SyncToAnimation()
    {
        if (_initializing)
            return;

        ApplyAnimCommands(Rows.Select(r => r.Command).ToList());
        _editor.Messenger.Send(new AnimCommandsPreviewedMessage());
    }

    /// <summary>Selects the given command (appending it when missing) in an already open window; null is ignored.</summary>
    public void SelectCommandOrAdd(WadAnimCommand? command)
    {
        if (command is not null)
            SelectCommand(command);
    }

    private void SelectCommand(WadAnimCommand command)
    {
        AnimCommandRow? match = Rows.FirstOrDefault(r => r.Command.Equals(command));
        if (match is not null)
        {
            SelectedRow = match;
            return;
        }

        // Append the command when it wasn't found.
        var row = new AnimCommandRow(command);
        Rows.Add(row);
        SelectedRow = row;
        SyncToAnimation();
    }

    private static IWindowOwner Owner => WPFUtils.GetWindowOwner();
}
