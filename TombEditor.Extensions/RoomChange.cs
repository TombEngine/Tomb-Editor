using System.Numerics;

namespace TombEditor.Extensions;

/// <summary>
/// Adds an empty room. Its floor is flat, its outer walls are plain and it has the ambient light that the level gives new rooms.
/// </summary>
/// <remarks>
/// Every room that an edit adds, also a copy and a flip room, takes a free place of the level, and a room that the same edit deletes still has its own. The edit is refused when the places do not suffice, or when the
/// level would have more rooms than its engine takes. The empty rooms get the lowest free numbers, then come the copies and then the flip rooms.
/// A room that is there cannot get another number; its copy can.
/// </remarks>
/// <param name="Position">
/// The corner with the smallest X and Z and the height of its floor in the level, in units. X and Z are whole sectors of 1024 units, and no coordinate is further than 1048576 units from the origin.
/// </param>
/// <param name="Width">The number of sectors along X, with the outer walls: at least 3, and at most as many as the engine takes, unless <see cref="AllowOversized"/> is set.</param>
/// <param name="Length">The number of sectors along Z, with the outer walls.</param>
/// <param name="Height">The height of the ceiling above the floor in units, above 0.</param>
public sealed record AddRoom(Vector3 Position, int Width, int Length, int Height) : LevelChange
{
    /// <summary>Gets the id for the room, made with <see cref="RoomId.CreateNew"/>, by which the other changes of the edit name it. Without it, the editor gives one.</summary>
    public RoomId? Id { get; init; }

    /// <summary>Gets the name. Without it, the room is named after its number.</summary>
    public string? Name { get; init; }

    /// <summary>
    /// Gets the number for the room (<see cref="LevelRoom.Number"/>), from 0 to 1023, which no room has before the edit. Without it, the room gets a free one that no other change of the edit names.
    /// </summary>
    public int? Number { get; init; }

    /// <summary>
    /// Gets whether the room can be larger than the engine takes, up to 255 sectors long and wide. A game may not show such a room correctly.
    /// </summary>
    public bool AllowOversized { get; init; }
}

/// <summary>
/// Copies a room as it is before the edit, with its sectors, textures, properties and objects. The copy has no portals and is no flip room and has none, whatever the source is. Its triggers point at what those of the source point at, and
/// its objects have no Lua names. <see cref="LevelEditOutcome.Copied"/> tells which object is a copy of which.
/// </summary>
/// <param name="Room">The room, which the level has before the edit.</param>
public sealed record CopyRoom(RoomId Room) : LevelChange
{
    /// <summary>Gets the id for the copy, made with <see cref="RoomId.CreateNew"/>, by which the other changes of the edit name it. Without it, the editor gives one.</summary>
    public RoomId? Id { get; init; }

    /// <summary>Gets the place of the copy (<see cref="AddRoom.Position"/>). Without it, the copy is where the source is before the edit.</summary>
    public Vector3? Position { get; init; }

    /// <summary>Gets the name. Without it, the copy is named after the source.</summary>
    public string? Name { get; init; }

    /// <summary>
    /// Gets the number for the copy (<see cref="LevelRoom.Number"/>), from 0 to 1023, which no room has before the edit. Without it, the copy gets a free one that no other change of the edit names.
    /// </summary>
    public int? Number { get; init; }
}

/// <summary>
/// Moves a room and its flip room, with all that is in them. A locked room is refused, unless <see cref="ChangeRoom.IsLocked"/> unlocks it in the same edit.
/// </summary>
/// <remarks>
/// A portal stays when the rooms on its two sides move equally far along X and Z. Any other one has to go: name it with <see cref="DeletePortal"/> or let all of them go with <see cref="WithPortals"/> of one of the two rooms, or the edit is refused.
/// </remarks>
/// <param name="Room">The room, or its flip room.</param>
/// <param name="Position">The new place (<see cref="AddRoom.Position"/>).</param>
public sealed record MoveRoom(RoomId Room, Vector3 Position) : LevelChange
{
    /// <summary>Gets whether the portals go that the move tears apart.</summary>
    public bool WithPortals { get; init; }
}

/// <summary>
/// Gives a room and its flip room another size. The sectors that stay keep their place in the level, with what is on them, and the outer walls move to the new edge. A room cannot be moved in the same edit.
/// </summary>
/// <remarks>
/// <para>
/// Portals and triggers lose the part that lies outside the new outer walls or, for a portal in an outer wall, on another wall than before, and go when nothing is left of them. The edit is refused then, unless it deletes them itself or says so
/// with <see cref="WithPortals"/> and <see cref="WithTriggers"/>. For a portal between two rooms, the word of one of them is enough. Ghost blocks outside go too. The other objects stay in the room, also when they are outside of it now.
/// </para>
/// <para>
/// The other changes of the edit name sectors as they are numbered after it.
/// </para>
/// </remarks>
/// <param name="Room">The room, or its flip room.</param>
/// <param name="Area">
/// The sectors that the room gets, with the outer walls, in the numbers that they have before the edit. It begins below 0 where the room grows to the west or to the south. Each side is at least 3 long and at most as long as the engine takes,
/// or as the room is already, unless <see cref="AllowOversized"/> is set.
/// </param>
public sealed record ResizeRoom(RoomId Room, SectorArea Area) : LevelChange
{
    /// <summary>Gets what the new sectors and the old outer walls inside the room become: a <see cref="LevelSectorKind.Wall"/>, or a <see cref="LevelSectorKind.Floor"/>.</summary>
    public LevelSectorKind Fill { get; init; } = LevelSectorKind.Wall;

    /// <summary>Gets whether portals can be cut or go.</summary>
    public bool WithPortals { get; init; }

    /// <summary>Gets whether triggers can be cut or go.</summary>
    public bool WithTriggers { get; init; }

    /// <summary>
    /// Gets whether the room can become larger than the engine takes, up to 255 sectors long and wide. A game may not show such a room correctly.
    /// </summary>
    public bool AllowOversized { get; init; }
}

/// <summary>
/// Deletes a room and its flip room, with all that is in them. At least one room of the level has to stay. An object that the edit moves to another room is saved.
/// </summary>
/// <remarks>
/// What other rooms lose has to be named: the edit is refused when it does not delete it itself and does not say so with <see cref="WithPortals"/> and <see cref="WithTriggers"/>.
/// </remarks>
/// <param name="Room">The room, or its flip room. <see cref="DeleteFlipRoom"/> deletes the flip room alone.</param>
public sealed record DeleteRoom(RoomId Room) : LevelChange
{
    /// <summary>Gets whether the portals go that lead to the room.</summary>
    public bool WithPortals { get; init; }

    /// <summary>Gets whether the triggers in other rooms go that point at the room or at an object in it, also those of a copy that the edit makes of this room.</summary>
    public bool WithTriggers { get; init; }
}

/// <summary>
/// Gives a room a flip room: a copy of the room as it is before the edit, with its portals, triggers, static meshes, lights and other objects that a flip room can have. Later changes of the size and the place of one go for both, and so do new
/// and deleted portals; all other changes go for one of the two rooms alone.
/// </summary>
/// <param name="Room">The room, which has no flip room and is none. It can be one that the edit adds.</param>
/// <param name="FlipMap">The number of the flipmap that swaps the two, from 0 to the highest one of the engine.</param>
public sealed record AddFlipRoom(RoomId Room, int FlipMap) : LevelChange
{
    /// <summary>Gets the id for the flip room, made with <see cref="RoomId.CreateNew"/>, by which the other changes of the edit name it. Without it, the editor gives one.</summary>
    public RoomId? Id { get; init; }
}

/// <summary>
/// Deletes the flip room of a room, with all that is in it. An object that the edit moves to another room is saved.
/// </summary>
/// <param name="Room">The room, or its flip room.</param>
public sealed record DeleteFlipRoom(RoomId Room) : LevelChange
{
    /// <summary>Gets whether the triggers in other rooms go that point at the flip room or at an object in it. Without it, the edit is refused when there are some that it does not delete itself.</summary>
    public bool WithTriggers { get; init; }
}
