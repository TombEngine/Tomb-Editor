#nullable enable

using TombLib.LevelData;
using TombLib.Services;
using TombLib.WPF.Dialogs;

namespace TombEditor.Features.Dialogs.EventSetEditor;

/// <summary>Opens the event set editor, of which there is one window at a time.</summary>
internal static class EventSetEditorTool
{
    /// <summary>Opens the event set editor, or activates the one that is open. One that shows the other kind of event sets is closed first.</summary>
    /// <param name="editor">The editor.</param>
    /// <param name="global">Whether it shows the global event sets; otherwise it shows those of the volumes.</param>
    /// <param name="owner">The window that owns it.</param>
    /// <param name="targetVolume">The volume whose event set the user chooses, or <see langword="null"/> to edit the event sets alone.</param>
    public static void Open(Editor editor, bool global, IWindowOwner? owner, VolumeInstance? targetVolume = null)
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

        EventSetEditorWindowViewModel.Show(editor, global, targetVolume, viewModel => dialogs.ShowTool(viewModel, owner, viewModel.ReleaseUndoBlock));
    }
}
