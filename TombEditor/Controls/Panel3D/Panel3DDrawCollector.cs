#nullable enable

using System;
using TombEditor.Rendering;
using TombLib.LevelData;

namespace TombEditor.Controls.Panel3D;

public partial class Panel3D
{
    private readonly RoomVisibility _visibility = new();

    private ReadOnlySpan<Room> CollectVisibleRooms()
    {
        var direction = _displayedCameraPosition - Camera.Target;
        _visibility.Collect(_editor.Level, _editor.SelectedRoom, ShowAllRooms, ShowPortals,
            _editor.Configuration.Rendering3D_DrawRoomsMaxDepth, direction);
        return _visibility.CullAndSort(_viewProjection, _displayedCameraPosition);
    }
}
