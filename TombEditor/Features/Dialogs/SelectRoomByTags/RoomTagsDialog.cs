#nullable enable

using TombEditor.Composition;
using TombEditor.Rooms;
using TombLib.LevelData.RoomEnvironment;
using TombLib.Services;

namespace TombEditor.Features.Dialogs.SelectRoomByTags;

/// <summary>Selects the rooms that have the tags that the user gives in the window.</summary>
/// <param name="rooms">Selects the rooms that match.</param>
/// <param name="windows">Makes and shows the window.</param>
internal sealed class RoomTagsDialog(MatchingRooms rooms, LevelWindows windows)
{
    /// <summary>Shows the window and selects the rooms.</summary>
    /// <param name="owner">The window that owns the dialog.</param>
    public void Select(IWindowOwner? owner)
    {
        SelectRoomByTagsWindowViewModel viewModel = windows.Create<SelectRoomByTagsWindowViewModel>();

        if (!windows.Show(viewModel, owner))
            return;

        string[] tags = viewModel.TagSearchText.Split(' ');

        rooms.Select(room => RoomTags.Match(room.Properties.Tags, tags, viewModel.FindAllTags));
    }
}
