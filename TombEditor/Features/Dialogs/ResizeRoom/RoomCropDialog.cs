#nullable enable

using Nickelony.Toolkit.MessageBox;
using TombEditor.Composition;
using TombEditor.Rooms;
using TombEditor.Selection;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.RoomEditing;
using TombLib.Services;
using TombLib.WPF;

namespace TombEditor.Features.Dialogs.ResizeRoom;

/// <summary>Crops or grows a room to the size that the user gives in the Resize room window.</summary>
/// <param name="selection">The selection of the user.</param>
/// <param name="cropping">Resizes rooms.</param>
/// <param name="windows">Makes and shows the window.</param>
internal sealed class RoomCropDialog(ISelectionService selection, RoomCropping cropping, LevelWindows windows)
{
    /// <summary>Resizes the selected room, with the selected sectors as the size that the window begins with (<see cref="Crop"/>).</summary>
    /// <param name="owner">The window that owns the dialogs.</param>
    /// <returns><see langword="false"/> when the user cancelled.</returns>
    public bool CropSelected(IWindowOwner? owner)
        => Crop(selection.Room, selection.Sectors.Bounds, owner);

    /// <summary>Shows the window, asks before portals or triggers are deleted, and resizes the room.</summary>
    /// <param name="room">The room.</param>
    /// <param name="area">The selected sectors, which the window begins with together with one sector around them; an area at or outside the border begins with the whole room.</param>
    /// <param name="owner">The window that owns the dialogs.</param>
    /// <returns><see langword="false"/> when the user cancelled.</returns>
    public bool Crop(Room room, RectangleInt2 area, IWindowOwner? owner)
    {
        area = area.X0 <= 0 || area.Y0 <= 0 || area.X1 <= 0 || area.Y1 <= 0
            ? room.LocalArea
            : area.Inflate(1);

        ResizeRoomWindowViewModel viewModel = windows.Create<ResizeRoomWindowViewModel>(room, area);

        if (!windows.Show(viewModel, owner))
            return false;

        if (RoomResize.RemovesPortalsOrTriggers(room, viewModel.NewArea)
            && UserDialogs.Show(owner, "Warning: if you crop this room, all portals in walls that move and all triggers outside the new area will be deleted. Do you want to continue?",
                "Crop room", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != MessageBoxOutcome.Yes)
        {
            return false;
        }

        cropping.Crop(room, viewModel.NewArea, viewModel.UseFloor);

        return true;
    }
}
