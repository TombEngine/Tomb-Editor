#nullable enable

using Nickelony.Toolkit.MessageBox;
using System.Collections.Generic;
using TombLib.Wad;
using TombLib.WPF;
using TombLib.WPF.Dialogs;
using WadTool.Features.Dialogs.SelectSlot;
using WadTool.Services;

namespace WadTool.Features.Main;

/// <summary>The questions of the object operations of the main window, as message boxes and the slot dialog over the main window.</summary>
public sealed class WadObjectPrompts : IWadObjectPrompts
{
    private readonly WadToolWindowSlot _slot;

    /// <summary>Initializes a new instance of the <see cref="WadObjectPrompts"/> class.</summary>
    /// <param name="slot">The holder of the main window, which owns the dialogs.</param>
    public WadObjectPrompts(WadToolWindowSlot slot)
        => _slot = slot;

    /// <inheritdoc />
    public bool ConfirmDeleteObjects(int count)
        => UserDialogs.Show(_slot.Owner, count == 1 ? "Do you really want to delete the selected object?" : $"Do you really want to delete {count} selected objects?", "Delete objects", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == MessageBoxOutcome.Yes;

    /// <inheritdoc />
    public IWadObjectId? PickSlot(Wad2 wad, IWadObjectId currentId, List<uint>? alreadyChosen, IEnumerable<uint>? allowedIds)
    {
        var viewModel = new SelectSlotWindowViewModel(wad, currentId, alreadyChosen, allowedIds);

        DialogHost.Show(viewModel, _slot.Owner);

        return viewModel.DialogResult == true ? viewModel.NewId : null;
    }

    /// <inheritdoc />
    public MessageBoxOutcome AskReplaceOccupiedSlot(string question)
        => UserDialogs.Show(_slot.Owner, question, "Occupied slot", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);

    /// <inheritdoc />
    public bool ConfirmConversionLosses(string question)
        => UserDialogs.Show(_slot.Owner, question, "Convert to Tomb Engine", MessageBoxButtons.OKCancel, MessageBoxIcon.Warning) == MessageBoxOutcome.OK;

    /// <inheritdoc />
    public void TellSlotUnavailable(string message)
        => UserDialogs.Show(_slot.Owner, message, "Copy objects", MessageBoxButtons.OK, MessageBoxIcon.Warning);

    /// <inheritdoc />
    public bool AskReplaceIncompatibleLara()
        => UserDialogs.Show(
            _slot.Owner,
            "You are trying to copy incompatible Lara object from legacy wad to TEN wad. \nReplace it with compatible Lara object from reference wad?",
            "Incompatible Lara object",
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Question) == MessageBoxOutcome.Yes;

    /// <inheritdoc />
    public void WarnReferenceWadMissing()
        => UserDialogs.Show(
            _slot.Owner,
            "Reference wad can't be loaded.\nCopying original Lara object which is incompatible with TEN.",
            "Incompatible Lara object",
            MessageBoxButtons.OK,
            MessageBoxIcon.Warning);
}
