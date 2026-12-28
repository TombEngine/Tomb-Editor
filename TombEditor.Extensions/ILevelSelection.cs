using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace TombEditor.Extensions;

/// <summary>
/// What is selected in the open level. It can be used on any thread. Selecting does not change the level and leaves the camera where it is.
/// Only Tomb Editor implements it, and a later version can add members.
/// </summary>
/// <remarks>The event is raised on the UI thread, shortly after the change. Several changes in a row can be one notice.</remarks>
public interface ILevelSelection
{
    /// <summary>Raised after something else was selected, and after another level was opened.</summary>
    event Func<LevelSelectionNotice, Task> Changed;

    /// <summary>Gets the selected rooms, the one that the editor works in first. The list is empty when no level is open.</summary>
    IReadOnlyList<RoomId> Rooms { get; }

    /// <summary>Gets the selected objects, or none.</summary>
    IReadOnlyList<ObjectId> Objects { get; }

    /// <summary>Gets the selected sectors of the first room as rectangles that do not overlap, or none.</summary>
    IReadOnlyList<SectorArea> Sectors { get; }

    /// <summary>
    /// Selects rooms. With another first room no sectors are selected.
    /// </summary>
    /// <param name="rooms">The rooms, the one to work in first. At least one is needed.</param>
    /// <exception cref="ArgumentException">The list is empty or has a room twice, or the level does not have one of the rooms.</exception>
    /// <exception cref="InvalidOperationException">No level is open.</exception>
    void SelectRooms(IReadOnlyList<RoomId> rooms);

    /// <summary>
    /// Selects objects. When the room of the first one is not selected, it becomes the selected room.
    /// </summary>
    /// <param name="objects">The objects, or an empty list for none.</param>
    /// <exception cref="ArgumentException">The level does not have one of the objects.</exception>
    /// <exception cref="InvalidOperationException">No level is open.</exception>
    void SelectObjects(IReadOnlyList<ObjectId> objects);

    /// <summary>
    /// Selects sectors of the first selected room.
    /// </summary>
    /// <param name="sectors">The sectors, or an empty list for none.</param>
    /// <exception cref="ArgumentException">Some of the sectors are outside of the room.</exception>
    /// <exception cref="InvalidOperationException">No level is open, or it has no rooms.</exception>
    void SelectSectors(IReadOnlyList<SectorArea> sectors);
}

/// <summary>
/// Tells that something else is selected in the level. The selection has it by then.
/// </summary>
public sealed record LevelSelectionNotice;
