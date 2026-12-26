#nullable enable

using System.Collections.Generic;
using TombEditor.Composition;
using TombEditor.Selection;
using TombLib.LevelData;
using TombLib.Services;

namespace TombEditor.Features.Dialogs.ChooseRoom;

/// <summary>Asks which of several rooms a new portal leads to.</summary>
/// <param name="selection">The selection of the user.</param>
/// <param name="windows">Shows the window.</param>
internal sealed class PortalDestinationDialog(ISelectionService selection, LevelWindows windows)
{
    /// <summary>Shows the window. The room that is picked in it is also selected, so that the user sees it, and stays selected.</summary>
    /// <param name="candidates">The rooms.</param>
    /// <param name="owner">The window that owns the dialog.</param>
    /// <returns>The room, or <see langword="null"/> when the user cancels.</returns>
    public Room? Choose(IEnumerable<Room> candidates, IWindowOwner? owner)
    {
        var chooser = new ChooseRoomWindowViewModel(
            "More than one possible room found that can be connected. Please choose one:",
            candidates,
            room =>
            {
                if (room != selection.Room)
                    selection.SelectRooms([room]);
            });

        return windows.Show(chooser, owner) ? chooser.SelectedRoom : null;
    }
}
