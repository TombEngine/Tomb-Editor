#nullable enable

using TombEditor.Composition;
using TombEditor.Rooms;
using TombLib.LevelData.RoomEnvironment;
using TombLib.Services;
using TombLib.Workbench.Commands;

namespace TombEditor.Features.Dialogs.SelectRoomByTags;

/// <summary>Selects the rooms that have the tags that the user gives in the window.</summary>
/// <param name="rooms">Selects the rooms that match.</param>
/// <param name="windows">Makes and shows the window.</param>
internal sealed class RoomTagsDialog(MatchingRooms rooms, LevelWindows windows)
{
    /// <summary>Shows the window and selects the rooms.</summary>
    /// <param name="owner">The window that owns the dialog.</param>
    /// <param name="tags">The tags, with spaces between them, or <see langword="null"/> to ask for them in the window.</param>
    /// <param name="needsAll">Whether a room needs all of the given tags.</param>
    /// <returns>How it ended.</returns>
    public CommandEnd Select(IWindowOwner? owner, string? tags = null, bool needsAll = false)
    {
        if (tags is null)
        {
            SelectRoomByTagsWindowViewModel viewModel = windows.Create<SelectRoomByTagsWindowViewModel>();

            if (!windows.Show(viewModel, owner))
                return CommandEnd.Cancelled;

            tags = viewModel.TagSearchText;
            needsAll = viewModel.FindAllTags;
        }

        string[] searched = tags.Split(' ');

        return MatchingRooms.GetEnd(rooms.Select(room => RoomTags.Match(room.Properties.Tags, searched, needsAll)));
    }
}
