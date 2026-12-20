#nullable enable

using System.Collections.Generic;
using System.Numerics;
using TombEditor.Rendering;
using TombLib.LevelData;

namespace TombEditor.Controls.Panel3D;

public partial class Panel3D
{
    private readonly RoomVisibility _visibility = new();

    private List<Room> CollectRoomsToDraw(Room baseRoom, bool includeNeighbours, Vector3 cameraPosition)
    {
        bool all = includeNeighbours && ShowAllRooms;
        bool portals = includeNeighbours && ShowPortals;
        var direction = portals && !all ? cameraPosition - Camera.Target : Vector3.Zero;
        return _visibility.Collect(_editor.Level, baseRoom, all, portals, _editor.Configuration.Rendering3D_DrawRoomsMaxDepth, direction);
    }

    private Room[] CollectVisibleRooms()
    {
        var cameraPosition = Camera.GetPosition();
        CollectRoomsToDraw(_editor.SelectedRoom, true, cameraPosition);
        return _visibility.CullAndSort(_viewProjection, cameraPosition);
    }
}
