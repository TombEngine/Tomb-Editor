#nullable enable

using TombEditor.Rooms;
using TombLib.LevelData.RoomEnvironment;
using TombLib.Services;
using TombLib.WPF.Dialogs;

namespace TombEditor.Features.Dialogs.SelectRoomByTags;

/// <summary>Selects the rooms that have the tags that the user gives in the window.</summary>
internal static class RoomTagsDialog
{
    /// <summary>Shows the window and selects the rooms.</summary>
    /// <param name="editor">The editor.</param>
    /// <param name="owner">The window that owns the dialog.</param>
    public static void Select(Editor editor, IWindowOwner? owner)
    {
        var viewModel = new SelectRoomByTagsWindowViewModel(editor);

        DialogHost.Show(viewModel, owner);

        if (viewModel.DialogResult != true)
            return;

        string[] tags = viewModel.TagSearchText.Split(' ');

        editor.Service<MatchingRooms>().Select(room => RoomTags.Match(room.Properties.Tags, tags, viewModel.FindAllTags));
    }
}
