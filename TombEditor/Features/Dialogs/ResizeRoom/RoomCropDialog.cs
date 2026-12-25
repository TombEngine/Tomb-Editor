#nullable enable

using Nickelony.Toolkit.MessageBox;
using TombEditor.Rooms;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.RoomEditing;
using TombLib.Services;
using TombLib.WPF;
using TombLib.WPF.Dialogs;

namespace TombEditor.Features.Dialogs.ResizeRoom;

/// <summary>Crops or grows a room to the size that the user gives in the Resize room window.</summary>
internal static class RoomCropDialog
{
    /// <summary>Shows the window, asks before portals or triggers are deleted, and resizes the room.</summary>
    /// <param name="editor">The editor.</param>
    /// <param name="room">The room.</param>
    /// <param name="area">The selected sectors, which the window begins with together with one sector around them; an area at or outside the border begins with the whole room.</param>
    /// <param name="owner">The window that owns the dialogs.</param>
    public static void Crop(Editor editor, Room room, RectangleInt2 area, IWindowOwner? owner)
    {
        area = area.X0 <= 0 || area.Y0 <= 0 || area.X1 <= 0 || area.Y1 <= 0
            ? room.LocalArea
            : area.Inflate(1);

        var viewModel = new ResizeRoomWindowViewModel(editor, room, area);

        DialogHost.Show(viewModel, owner);

        if (viewModel.DialogResult != true)
            return;

        if (RoomResize.RemovesPortalsOrTriggers(room, viewModel.NewArea)
            && UserDialogs.Show(owner, "Warning: if you crop this room, all portals and triggers outside the new area will be deleted. Do you want to continue?",
                "Crop room", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != MessageBoxOutcome.Yes)
        {
            return;
        }

        editor.Service<RoomCropping>().Crop(room, viewModel.NewArea, viewModel.UseFloor);
    }
}
