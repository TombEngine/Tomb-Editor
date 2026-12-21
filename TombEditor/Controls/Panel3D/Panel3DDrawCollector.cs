#nullable enable

using System;
using System.Collections.Generic;
using System.Numerics;
using TombEditor.Rendering;
using TombLib.LevelData;

namespace TombEditor.Controls.Panel3D;

public partial class Panel3D
{
    private readonly RoomVisibility _visibility = new();

    private List<Room> CollectRoomsToDraw(Room baseRoom, bool includeNeighbours)
    {
        bool all = includeNeighbours && ShowAllRooms;
        bool portals = includeNeighbours && ShowPortals;
        var direction = portals && !all ? _displayedCameraDirection : Vector3.Zero;
        return _visibility.Collect(_editor.Level, baseRoom, all, portals, _editor.Configuration.Rendering3D_DrawRoomsMaxDepth, direction);
    }

    private ReadOnlySpan<Room> CollectVisibleRooms()
    {
        CollectRoomsToDraw(_editor.SelectedRoom, true);
        return _visibility.CullAndSort(_viewProjection, _displayedCameraPosition);
    }
}
