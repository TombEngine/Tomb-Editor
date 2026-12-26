#nullable enable

using System.Collections.Generic;
using TombLib.LevelData;
using TombLib.Services;
using TombLib.WPF.Dialogs;

namespace TombEditor.Features.Dialogs.ChooseRoom;

/// <summary>Asks which of several rooms a new portal leads to.</summary>
internal static class PortalDestinationDialog
{
    /// <summary>Shows the window. The room that is picked in it is also selected, so that the user sees it, and stays selected.</summary>
    /// <param name="editor">The editor.</param>
    /// <param name="candidates">The rooms.</param>
    /// <param name="owner">The window that owns the dialog.</param>
    /// <returns>The room, or <see langword="null"/> when the user cancels.</returns>
    public static Room? Choose(Editor editor, IEnumerable<Room> candidates, IWindowOwner? owner)
    {
        var chooser = new ChooseRoomWindowViewModel(
            "More than one possible room found that can be connected. Please choose one:",
            candidates,
            room => editor.SelectedRoom = room);

        DialogHost.Show(chooser, owner);

        return chooser.DialogResult == true ? chooser.SelectedRoom : null;
    }
}
