using System.Collections.Generic;
using TombLib.LevelData;

namespace TombEditor.Selection;

/// <summary>
/// What the user selected in one level: the rooms, the object, the sectors of the selected room, the sectors that the pointer highlights, the room selected before, and whether
/// sectors or a spatial object were selected last. One instance belongs to one level session; it starts with the room that the level opens with and nothing else selected, and
/// the settings of the level keep that room as the one to open with.
/// </summary>
/// <remarks>
/// <para>
/// A change is committed first and then announced on the messenger of the editor (<see cref="RoomSelectionChangedMessage"/>, <see cref="ObjectSelectionChangedMessage"/>,
/// <see cref="SectorSelectionChangedMessage"/>, <see cref="SectorHighlightChangedMessage"/>). All values are one state, so a change of the rooms and the sectors that it clears
/// is one step: a recipient of the room message already reads the sectors as cleared. The values can be read on any thread; the changes are made on the UI thread.
/// </para>
/// <para>
/// The service checks what it can check without the level (a room list with rooms in it, an object inside a room); whether a room or an object belongs to the level is the caller's
/// check. Once its session ends, the service keeps its last values and ignores every change.
/// </para>
/// </remarks>
public interface ISelectionService
{
    /// <summary>Gets the selected rooms, the first of them the selected room. The list is empty only for a level without rooms.</summary>
    IReadOnlyList<Room> Rooms { get; }

    /// <summary>Gets the selected room (the first of <see cref="Rooms"/>), or <see langword="null"/> for a level without rooms.</summary>
    Room? Room { get; }

    /// <summary>
    /// Gets the room that was selected before the selected room, by its place in the rooms of the level: the room that is at that place now, which is <see langword="null"/>
    /// when the place is empty. Before another room was selected, or when the room selected before was not in the level at the time of the change, it is the first place of the level; a place emptied since gives <see langword="null"/>.
    /// </summary>
    Room? PreviousRoom { get; }

    /// <summary>Gets the selected object, or <see langword="null"/> for none.</summary>
    ObjectInstance? Object { get; }

    /// <summary>Gets the selected sectors of the selected room, or <see cref="SectorSelection.None"/>.</summary>
    SectorSelection Sectors { get; }

    /// <summary>Gets the sectors that the pointer highlights, or <see cref="SectorSelection.None"/>.</summary>
    SectorSelection HighlightedSectors { get; }

    /// <summary>Gets what was selected last: sectors, a spatial object, or nothing yet.</summary>
    LastSelectionType LastKind { get; }

    /// <summary>
    /// Selects rooms. Another list of rooms (other rooms, or the same rooms in another order) also selects no sectors, since the sectors belong to the room that was selected,
    /// and the settings of the level keep the new selected room as the one to open with; the same list again changes nothing.
    /// </summary>
    /// <param name="rooms">The rooms, the selected room first: at least one, none twice, none <see langword="null"/>.</param>
    /// <exception cref="System.ArgumentException">The list is empty, holds <see langword="null"/>, or holds a room twice.</exception>
    void SelectRooms(IReadOnlyList<Room> rooms);

    /// <summary>
    /// Selects the room that the level of the session opens with: the room that its settings keep as the last selected one, or else its first room. A level without rooms
    /// selects nothing.
    /// </summary>
    void SelectStartRoom();

    /// <summary>
    /// Selects an object, or none. A spatial object (<see cref="ISpatial"/>) makes <see cref="LastKind"/> <see cref="LastSelectionType.SpatialObject"/>, also when it is already
    /// selected, because selecting it again after sectors makes it the target of the next raise. The sectors stay selected.
    /// </summary>
    /// <param name="instance">The object, which is inside a room, or <see langword="null"/> for none.</param>
    /// <exception cref="System.ArgumentException">The object is not inside a room.</exception>
    void SelectObject(ObjectInstance? instance);

    /// <summary>
    /// Takes an object that was removed from the level out of the selection: the object itself is deselected, and an item is taken out of a selected group, which is deselected
    /// when it ends up empty.
    /// </summary>
    /// <param name="removed">The object that was removed.</param>
    void Forget(ObjectInstance removed);

    /// <summary>
    /// Records that a spatial object was picked without changing the selected object (a pick with Alt, or one of a group): <see cref="LastKind"/> becomes
    /// <see cref="LastSelectionType.SpatialObject"/>.
    /// </summary>
    void NoteObjectSelected();

    /// <summary>
    /// Selects sectors. Any selection other than <see cref="SectorSelection.None"/> makes <see cref="LastKind"/> <see cref="LastSelectionType.Sector"/>, even when it equals the current one,
    /// because selecting the same sectors again after an object makes the sectors the target of the next raise.
    /// </summary>
    /// <param name="selection">The sectors, or <see cref="SectorSelection.None"/> for none.</param>
    void SelectSectors(SectorSelection selection);

    /// <summary>Selects no sectors. <see cref="LastKind"/> stays as it is.</summary>
    void ClearSectors();

    /// <summary>Sets the sectors that the pointer highlights.</summary>
    /// <param name="highlight">The sectors, or <see cref="SectorSelection.None"/> for none.</param>
    void HighlightSectors(SectorSelection highlight);
}
