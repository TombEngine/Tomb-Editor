#nullable enable

using System;
using TombEditor.Composition;
using TombLib.LevelData;
using TombLib.Services;
using TombLib.WPF.Dialogs;

namespace TombEditor.Features.Dialogs.EventSetEditor;

/// <summary>Opens the event set editor, of which there is one window at a time.</summary>
/// <param name="windows">Makes and shows the window.</param>
internal sealed class EventSetEditorTool(ToolWindows windows)
{
    /// <summary>Opens the event set editor, or activates the one that is open. One that shows the other kind of event sets is closed first.</summary>
    /// <param name="global">Whether it shows the global event sets; otherwise it shows those of the volumes.</param>
    /// <param name="owner">The window that owns it.</param>
    /// <param name="targetVolume">The volume whose event set the user chooses, or <see langword="null"/> to edit the event sets alone.</param>
    public void Open(bool global, IWindowOwner? owner, VolumeInstance? targetVolume = null)
    {
        DialogHost dialogs = DialogHost.Current;

        if (dialogs.FindTool<EventSetEditorWindowViewModel>() is { } open)
        {
            if (open.GlobalMode == global)
            {
                dialogs.ActivateTool(open);
                return;
            }

            dialogs.CloseTool(open);
        }

        Show(global, targetVolume, viewModel => windows.Show(viewModel, owner, viewModel.ReleaseUndoBlock));
    }

    /// <summary>
    /// Creates the view model, which blocks undo, and hands it to <paramref name="show"/>. If showing fails, the block is released
    /// and the exception goes on, so a window that was never built cannot leave undo blocked.
    /// </summary>
    internal void Show(bool global, VolumeInstance? instance, Action<EventSetEditorWindowViewModel> show)
    {
        var viewModel = windows.Create<EventSetEditorWindowViewModel>(instance is null ? [global] : [global, instance]);

        try
        {
            show(viewModel);
        }
        catch
        {
            viewModel.ReleaseUndoBlock();
            throw;
        }
    }
}
