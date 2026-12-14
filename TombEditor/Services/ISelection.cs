#nullable enable

using System.Collections.Generic;
using TombLib.LevelData;
using TombLib.Utils;
using TombLib.Wad;

namespace TombEditor.Services;

/// <summary>
/// What the user has selected: rooms, sectors, an object, a texture, the items chosen in the item browser, and the bookmark.
/// </summary>
public interface ISelection
{
    /// <summary>Gets or sets the first selected room, or <see langword="null"/> before any room is selected.</summary>
    Room? SelectedRoom { get; set; }

    /// <summary>Gets or sets the selected rooms; the list holds at least one room.</summary>
    IReadOnlyList<Room> SelectedRooms { get; set; }

    /// <summary>Gets the room that was selected before the current one, or <see langword="null"/> when there is none.</summary>
    Room? PreviousRoom { get; }

    /// <summary>Gets or sets the selected object, or <see langword="null"/> for none.</summary>
    ObjectInstance? SelectedObject { get; set; }

    /// <summary>Gets or sets the selected sectors of the selected room.</summary>
    SectorSelection SelectedSectors { get; set; }

    /// <summary>Gets or sets the sectors that the pointer highlights.</summary>
    SectorSelection HighlightedSectors { get; set; }

    /// <summary>Gets or sets the selected texture area.</summary>
    TextureArea SelectedTexture { get; set; }

    /// <summary>Gets or sets the bookmarked object, or <see langword="null"/> for none; an object that left the level is not returned.</summary>
    ObjectInstance? BookmarkedObject { get; set; }

    /// <summary>Gets or sets the items that the user chose in the item browser.</summary>
    IReadOnlyList<IWadObject> ChosenItems { get; set; }

    /// <summary>Gets or sets the highlighted split: 0 for none, 1 to 9 make the sector keys act as if that number key was pressed.</summary>
    int HighlightedSplit { get; set; }

    /// <summary>Determines whether a room is one of the selected rooms.</summary>
    /// <param name="room">The room.</param>
    /// <returns><see langword="true"/> when the room is selected.</returns>
    bool SelectedRoomsContains(Room room);

    /// <summary>Selects one room.</summary>
    /// <param name="newRoom">The room.</param>
    void SelectRoom(Room newRoom);

    /// <summary>Selects rooms.</summary>
    /// <param name="newRooms">The rooms.</param>
    /// <param name="prioritizeCurrentRoom">Whether the current room stays the first of the selection when it is among the new rooms.</param>
    void SelectRooms(IEnumerable<Room> newRooms, bool prioritizeCurrentRoom = false);

    /// <summary>Selects rooms and moves the camera to them.</summary>
    /// <param name="newRooms">The rooms.</param>
    void SelectRoomsAndResetCamera(IEnumerable<Room> newRooms);

    /// <summary>Selects an object, in its room, and shows it.</summary>
    /// <param name="objectInstance">The object.</param>
    void ShowObject(ObjectInstance objectInstance);
}
