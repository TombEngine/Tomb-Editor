#nullable enable

using System;
using System.Collections.Generic;
using TombEditor.Rendering;
using TombLib.LevelData;

namespace TombEditor.Controls.Panel3D;

internal partial class Panel3D
{
    private readonly RoomVisibility _visibility = new();

    /// <summary>Finds the rooms that the camera of the frame sees. The pointer picks in these until the next frame.</summary>
    internal ReadOnlySpan<Room> CollectVisibleRooms()
    {
        CollectShownRooms();
        return _visibility.CullAndSort(_viewProjection, _displayedCameraPosition);
    }

    // The rooms that the settings of the view show, whether the camera sees them or not. The list is good until the next call.
    private List<Room> CollectShownRooms()
    {
        var direction = _displayedCameraPosition - Camera.Target;
        return _visibility.Collect(_document.Value.Level, _selection.Value.Room!, ShowAllRooms, ShowPortals, View.DrawRoomsMaxDepth, direction);
    }
}
