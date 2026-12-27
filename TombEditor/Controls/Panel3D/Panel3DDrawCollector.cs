#nullable enable

using System;
using TombEditor.Rendering;
using TombLib.LevelData;

namespace TombEditor.Controls.Panel3D;

internal partial class Panel3D
{
    private readonly RoomVisibility _visibility = new();

    /// <summary>Finds the rooms that the camera of the frame sees. The pointer picks in these until the next frame.</summary>
    internal ReadOnlySpan<Room> CollectVisibleRooms()
    {
        var direction = _displayedCameraPosition - Camera.Target;
        _visibility.Collect(_document.Value.Level, _selection.Value.Room!, ShowAllRooms, ShowPortals, View.DrawRoomsMaxDepth, direction);
        return _visibility.CullAndSort(_viewProjection, _displayedCameraPosition);
    }
}
