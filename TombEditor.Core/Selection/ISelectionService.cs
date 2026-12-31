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
/// A change is committed first and then announced on the messenger of the program (<see cref="RoomSelectionChangedMessage"/>, <see cref="ObjectSelectionChangedMessage"/>,
/// <see cref="SectorSelectionChangedMessage"/>, <see cref="SectorHighlightChangedMessage"/>, <see cref="LastSelectionKindChangedMessage"/>). All values are one state, so a change of the rooms and the sectors that it clears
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

    /// <summary>Gets the selected object, which is an <see cref="ObjectGroup"/> for several objects, or <see langword="null"/> for none.</summary>
    ObjectInstance? Object { get; }

    /// <summary>
    /// Gets everything that is selected: <see cref="Object"/> first, as one entry also when it is a group, and after it the objects that were selected with it (<see cref="SelectObjects"/>)
    /// and that no group can hold. The list is empty when nothing is selected.
    /// </summary>
    IReadOnlyList<ObjectInstance> Objects { get; }

    /// <summary>Gets the selected sectors of the selected room, or <see cref="SectorSelection.None"/>.</summary>
    SectorSelection Sectors { get; }

    /// <summary>Gets the sectors that the pointer highlights, or <see cref="SectorSelection.None"/>.</summary>
    SectorSelection HighlightedSectors { get; }

    /// <summary>Gets what was selected last: sectors, a spatial object, a trigger or a portal after sectors, or nothing yet.</summary>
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
    /// selected, because selecting it again after sectors makes it the target of the next raise. Any other object that is selected after sectors makes it
    /// <see cref="LastSelectionType.ObjectAfterSector"/>. The sectors stay selected.
    /// </summary>
    /// <param name="instance">The object, which is inside a room of the level, or <see langword="null"/> for none.</param>
    /// <exception cref="System.ArgumentException">The object is not inside a room of the level.</exception>
    void SelectObject(ObjectInstance? instance);

    /// <summary>
    /// Selects several objects at once, or none. The objects with a free position become <see cref="Object"/>: one alone as itself, several as one <see cref="ObjectGroup"/> whose root is
    /// the first of them, the same selection that picking them in the 3D view makes. The others (ghost blocks) cannot be in a group: they are selected beside it (<see cref="Objects"/>), and
    /// with nothing but such objects the first of them is <see cref="Object"/>. Selecting the same objects again changes nothing, and a selected group stays the same instance.
    /// </summary>
    /// <remarks>
    /// What is done to <see cref="Object"/> (a move, a copy) leaves the objects beside it alone; a command that takes them too, such as a delete, reads <see cref="Objects"/>. The raise and lower
    /// commands take every ghost block of <see cref="Objects"/> when nothing with a free position is selected; a copy and a cut take one ghost block and refuse several.
    /// </remarks>
    /// <param name="instances">The objects, each inside a room and none of them a group.</param>
    /// <exception cref="System.ArgumentException">An object is not inside a room, or is a group.</exception>
    void SelectObjects(IReadOnlyList<ObjectInstance> instances);

    /// <summary>
    /// Takes an object that was removed from the level out of the selection: the object itself is deselected, and a member of a selected group is taken out of the group. The
    /// objects that were selected with it stay selected: a member that is left alone is selected as itself, as <see cref="SelectObjects"/> selects one object. <see cref="LastKind"/> stays as
    /// it is, because nothing was picked.
    /// </summary>
    /// <param name="removed">The object that was removed.</param>
    void Forget(ObjectInstance removed);

    /// <summary>
    /// Selects the object that took the place of a selected one, such as the cut part of a trigger after the room got another size. The objects that were selected with it stay selected, and
    /// <see cref="LastKind"/> stays as it is, because nothing was picked. Nothing happens when the old object is not selected.
    /// </summary>
    /// <param name="old">The object that is gone. It is no member of a selected group.</param>
    /// <param name="current">The object that is there instead, inside a room.</param>
    void Replace(ObjectInstance old, ObjectInstance current);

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
