#nullable enable

using System;
using System.Drawing;
using TombEditor.Documents;
using TombEditor.Selection;
using TombEditor.Sessions;
using TombLib;
using TombLib.Input;
using TombLib.LevelData;
using TombLib.LevelData.RoomEditing;
using TombLib.Workbench.Settings;
using TombLib.WPF.Input;

namespace TombEditor.Controls.Panel3D.Gestures;

/// <summary>
/// The drag of the portal digger: it pulls the side of the room that the press made away from the portal, or pushes it back. The making of the room records the undo step, so the drag records none. The new
/// room can be the selected one, and the drag goes on when it gets selected.
/// </summary>
/// <param name="selection">The selection of the open level.</param>
/// <param name="document">The open level and its step height.</param>
/// <param name="edits">What moves rooms.</param>
/// <param name="view">The settings of the view.</param>
/// <param name="redrawRoom">Has the view draw a room anew.</param>
/// <param name="turnToRoom">Turns a way of the pointer from the axes of the view to the ones of the room, as the camera looks. It gives the way along X or, without the flag, along Z.</param>
/// <param name="room">The new room.</param>
/// <param name="pressed">Where the button was pressed, in pixels of the view.</param>
/// <param name="direction">The side of the pressed room that the new room is at.</param>
internal sealed class PortalDigGesture(
    ICurrent<ISelectionService> selection,
    ICurrent<ILevelDocument> document,
    ViewportEdits edits,
    SettingsSnapshot<Panel3DSettings> view,
    Action<Room?> redrawRoom,
    Func<Point, bool, int> turnToRoom,
    Room room,
    Point pressed,
    PortalDirection direction) : SteppedDragGesture(selection, view, redrawRoom, room, pressed)
{
    // The sectors along a side of the room, with both border walls.
    private const int MaxSectors = 32;

    private bool IsAtWall => direction is not (PortalDirection.Floor or PortalDirection.Ceiling);

    /// <inheritdoc/>
    public override void Begin()
        => HighlightRoom();

    /// <inheritdoc/>
    protected override bool Drag(Point step, int height)
    {
        RedrawRoom();

        RectangleInt2 area = Room.LocalArea;
        (int floor, int ceiling) = (Room.GetLowestCorner(), Room.GetHighestCorner());
        int rise = 0;

        if (IsAtWall)
        {
            area = PullSide(area, step);
        }
        else
        {
            bool isBelow = direction == PortalDirection.Floor;

            rise = step.Y * (KeyboardState.ModifierKeys.HasFlag(EditorKey.Shift) ? document.Value.IncrementReference : document.Value.IncrementReference * 4);

            // Pushed any further, the room would have no height left.
            if (ceiling - floor + (isBelow ? -rise : rise) <= 0)
                return false;

            // The side at the portal stays where it is: the room moves with the pointer, and the heights of that side change against it.
            (floor, ceiling) = isBelow ? (0, -rise) : (-rise, 0);
        }

        if (!IsRoomSize(area.Width) || !IsRoomSize(area.Height))
            return true;

        RoomArea.Resize(Room, document.Value.Level, area, floor, ceiling, IsAtWall ? true : null);
        edits.RoomMoves.Move(Room.Versions, new VectorInt3(0, rise, 0));
        HighlightRoom();

        return true;
    }

    private static bool IsRoomSize(int length)
        => length + 1 is >= RoomResize.MinDimensions and <= MaxSectors;

    private RectangleInt2 PullSide(RectangleInt2 area, Point step)
    {
        bool isAlongX = direction is PortalDirection.WallNegativeX or PortalDirection.WallPositiveX;
        int way = turnToRoom(new Point(step.X, -step.Y), isAlongX);
        VectorInt2 pull = isAlongX ? new VectorInt2(way, 0) : new VectorInt2(0, way);

        if (direction is PortalDirection.WallNegativeX or PortalDirection.WallNegativeZ)
            area.Start += pull;
        else
            area.End += pull;

        return area;
    }

    // The new room is not the selected one when it was made without selecting it.
    private void HighlightRoom()
    {
        if (Room == Selection.Room)
            Selection.HighlightSectors(new SectorSelection { Region = Room.LocalArea });
    }
}
