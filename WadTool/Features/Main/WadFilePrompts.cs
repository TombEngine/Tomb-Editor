#nullable enable

using Microsoft.Win32;
using Nickelony.Toolkit.MessageBox;
using System.IO;
using TombLib.LevelData;
using TombLib.Utils;
using TombLib.Wad;
using TombLib.WPF;
using TombLib.WPF.Dialogs;
using TombLib.WPF.Services;
using WadTool.Features.Dialogs.NewWad2;
using WadTool.Services;

namespace WadTool.Features.Main;

/// <summary>The questions of the file operations of the main window, as message boxes and file dialogs over the main window.</summary>
public sealed class WadFilePrompts : IWadFilePrompts
{
    private readonly WadToolWindowSlot _slot;

    /// <summary>Initializes a new instance of the <see cref="WadFilePrompts"/> class.</summary>
    /// <param name="slot">The holder of the main window, which owns the dialogs.</param>
    public WadFilePrompts(WadToolWindowSlot slot)
        => _slot = slot;

    /// <inheritdoc />
    public IDialogHandler LoadQuestions
        => new GraphicalDialogHandler(_slot.Owner);

    /// <inheritdoc />
    public MessageBoxOutcome AskToSaveChanges()
        => UserDialogs.Show(_slot.Owner, "You have unsaved changes. Do you want to save changes?", "Confirm", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);

    /// <inheritdoc />
    public string? PickWadToOpen(string? previousPath, bool destination)
    {
        var dialog = new OpenFileDialog();

        if (!string.IsNullOrWhiteSpace(previousPath))
        {
            try
            {
                dialog.InitialDirectory = Path.GetDirectoryName(previousPath);
                dialog.FileName = Path.GetFileName(previousPath);
            }
            catch
            {
                // ignored
            }
        }

        dialog.Filter = Wad2.FileExtensions.GetFilter();
        dialog.Title = "Open " + (destination ? "destination" : "source") + " WAD - Wad2 - Level";

        return dialog.ShowDialog(_slot.Owner) == true ? dialog.FileName : null;
    }

    /// <inheritdoc />
    public string? PickWadToSave(string? currentPath)
    {
        var dialog = new SaveFileDialog();

        if (!string.IsNullOrWhiteSpace(currentPath))
        {
            dialog.InitialDirectory = Path.GetDirectoryName(currentPath);
            dialog.FileName = Path.GetFileName(currentPath);
        }

        dialog.Filter = Wad2Writer.FileFormats.GetFilter();
        dialog.Title = "Save Wad2";
        dialog.AddExtension = true;

        return dialog.ShowDialog(_slot.Owner) == true ? dialog.FileName : null;
    }

    /// <inheritdoc />
    public bool ConfirmReplaceChangedFile(string path)
        => UserDialogs.Show(_slot.Owner, string.Format(AppLocalization.Instance["WadTool.WadFiles.MsgChangedFile"], path), AppLocalization.Instance["WadTool.WadFiles.ChangedFileCaption"],
            MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) == MessageBoxOutcome.Yes;

    /// <inheritdoc />
    public void ShowSaveError(string path, string reason)
        => UserDialogs.Show(_slot.Owner, string.Format(AppLocalization.Instance["WadTool.WadFiles.MsgSaveFailed"], path, reason), AppLocalization.Instance["WadTool.WadFiles.SaveFailedCaption"], MessageBoxIcon.Error);

    /// <inheritdoc />
    public TRVersion.Game? PickNewWadGameVersion()
    {
        var viewModel = new NewWad2WindowViewModel();

        DialogHost.Show(viewModel, _slot.Owner);

        return viewModel.DialogResult == true ? viewModel.SelectedGameVersion : null;
    }

    /// <inheritdoc />
    public string? PickReferenceLevel()
        => ReferenceLevelPrompt.Browse(_slot.Owner);
}
