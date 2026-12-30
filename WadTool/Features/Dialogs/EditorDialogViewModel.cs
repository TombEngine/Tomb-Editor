#nullable enable

using Nickelony.Toolkit.MessageBox;
using System;
using TombLib.Services;
using TombLib.WPF;
using TombLib.WPF.Dialogs;

namespace WadTool.Features.Dialogs;

/// <summary>The base of the editor windows of WadTool that ask what to do with unsaved changes before they close.</summary>
public abstract class EditorDialogViewModel : DialogViewModel
{
    /// <summary>Asks whether the unsaved changes are kept, and records the answer as the result of the dialog.</summary>
    /// <param name="owner">The window that owns the question.</param>
    /// <param name="message">The question.</param>
    /// <param name="save">Saves the changes before the result is recorded, and returns <see langword="false"/> to keep the window open. An editor that saves when it has closed gives none.</param>
    /// <returns><see langword="false"/> when the window stays open.</returns>
    protected bool AskToKeepChanges(IWindowOwner? owner, string message, Func<bool>? save = null)
    {
        MessageBoxOutcome answer = UserDialogs.Show(owner, message, AppLocalization.Instance["WadTool.UnsavedChanges.Caption"],
            MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);

        if (answer is not (MessageBoxOutcome.Yes or MessageBoxOutcome.No))
            return false;

        bool keep = answer == MessageBoxOutcome.Yes;

        if (keep && save?.Invoke() == false)
            return false;

        RecordResult(keep);

        return true;
    }
}
