using System.Collections.Generic;
using System.Linq;
using TombEditor.Selection;
using TombEditor.Settings;
using TombEditor.Viewport;
using TombLib.LevelData;
using TombLib.Workbench.Settings;

namespace TombEditor.Navigation;

/// <summary>
/// Goes to rooms and objects of the level of one session: it selects them and frames them with the camera of the 3D view.
/// </summary>
/// <param name="selection">The selection of the session.</param>
/// <param name="settings">The settings, which tell whether the camera frames a room that was gone to.</param>
/// <param name="camera">The requests to the 3D view.</param>
public sealed class RoomNavigation(ISelectionService selection, ISettings settings, ICameraRequests camera)
{
    /// <summary>
    /// Selects one room with no sectors selected, and frames it when the settings say so (<see cref="ViewportSettings.ResetCameraOnRoomSwitch"/>). The room that is selected first
    /// already stays as it is, with the other selected rooms and the sectors.
    /// </summary>
    /// <param name="room">The room.</param>
    public void SelectRoom(Room room)
    {
        if (selection.Room == room)
            return;

        selection.ClearSectors();
        selection.SelectRooms([room]);

        if (settings.Get(ViewportSettings.ResetCameraOnRoomSwitch))
            camera.ResetCamera(newCamera: true);
    }

    /// <summary>Selects rooms and leaves the camera where it is.</summary>
    /// <param name="rooms">The rooms; an empty list keeps the selection.</param>
    /// <param name="keepRoomFirst">Whether the room that is selected first stays the first one, when it is among the rooms.</param>
    public void SelectRooms(IEnumerable<Room> rooms, bool keepRoomFirst = false)
    {
        Room[] chosen = [.. rooms];

        if (chosen.FirstOrDefault() is null)
            return;

        if (keepRoomFirst && selection.Room is { } first && chosen.Contains(first))
            chosen = [.. chosen.OrderBy(room => room != first)];

        selection.SelectRooms(chosen);
    }

    /// <summary>Selects rooms, and frames the first one when it is another room than before.</summary>
    /// <param name="rooms">The rooms; an empty list keeps the selection.</param>
    public void SelectRoomsAndResetCamera(IEnumerable<Room> rooms)
    {
        Room? previous = selection.Room;

        SelectRooms(rooms);

        if (selection.Room != previous)
            camera.ResetCamera(newCamera: true);
    }

    /// <summary>Selects an object, and first its room (<see cref="SelectRoom"/>) when that is not among the selected rooms.</summary>
    /// <param name="instance">The object, which is in a room.</param>
    public void ShowObject(ObjectInstance instance)
    {
        if (!selection.Rooms.Contains(instance.Room))
            SelectRoom(instance.Room);

        selection.SelectObject(instance);
    }
}
