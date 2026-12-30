using System.Collections.Generic;

namespace TombEditor.Extensions;

/// <summary>
/// The ways to turn or mirror rooms.
/// </summary>
public enum RoomTurn
{
    /// <summary>A quarter turn clockwise, as the 2D map shows it.</summary>
    Clockwise,

    /// <summary>A quarter turn counterclockwise.</summary>
    Counterclockwise,

    /// <summary>What is at the greatest X comes to the smallest and the other way round.</summary>
    MirrorX,

    /// <summary>What is at the greatest Z comes to the smallest and the other way round.</summary>
    MirrorZ
}

/// <summary>
/// Turns or mirrors rooms and their flip rooms together around their common middle, with all that is in them, as the commands of the editor do with the selected rooms.
/// </summary>
/// <remarks>
/// <para>
/// This is an edit of its own; <see cref="ILevelEdits.RunGroupAsync"/> makes several edits one undo step. The camera of the user stays where it is, and what was selected still is. Locked rooms are turned too, as by hand.
/// </para>
/// <para>
/// A turned room is a new one: <see cref="LevelEditOutcome.AddedRooms"/> has the ids of the new rooms, each followed by its flip room, in the order of <paramref name="Rooms"/>. The objects, the portals between the rooms and the triggers keep their ids,
/// and the triggers of other rooms point at the new rooms.
/// </para>
/// </remarks>
/// <param name="Rooms">The rooms, or their flip rooms, at least one.</param>
/// <param name="Turn">How to turn or mirror them.</param>
/// <example>
/// Puts a mirrored copy of two rooms, without the portals between them, beside the rooms:
/// <code>
/// await edits.RunGroupAsync("Mirrored copy", async () =&gt;
/// {
///     LevelEditOutcome copies = await edits.ApplyAsync(new LevelEdit("Copy", [.. rooms.Select(room =&gt; new CopyRoom(room.Id) { Position = room.Position + new Vector3(30 * 1024, 0, 0) })]));
///     await edits.ApplyAsync(new LevelEdit("Mirror", [new TurnRooms(copies.AddedRooms, RoomTurn.MirrorX)]));
/// });
/// </code>
/// </example>
public sealed record TurnRooms(IReadOnlyList<RoomId> Rooms, RoomTurn Turn) : LevelChange
{
    /// <summary>Gets whether the portals to other rooms go. Without it, the edit is refused when there are some.</summary>
    public bool WithPortals { get; init; }
}

/// <summary>
/// Merges rooms side by side into one, with their flip rooms when one of them has one. This is an edit of its own (<see cref="TurnRooms"/>).
/// </summary>
/// <remarks>
/// The first room that has a flip room takes the others in, or the first room when none has one. It keeps its id, and the objects keep theirs. The other rooms go, and what pointed at them points at this room. What lies between the rooms
/// becomes walls. The camera of the user stays where it is, and the merged room is selected where one of the rooms was.
/// </remarks>
/// <param name="Rooms">The rooms, or their flip rooms, at least two. A sector that several of them have is the one of the first.</param>
public sealed record MergeRooms(IReadOnlyList<RoomId> Rooms) : LevelChange
{
    /// <summary>Gets whether the rooms can lie over each other. Without it, the edit is refused when a sector within the outer walls is in several rooms.</summary>
    public bool AllowOverlap { get; init; }

    /// <summary>
    /// Gets whether the merged room can be larger than the engine takes, up to 255 sectors long and wide. A game may not show such a room correctly.
    /// </summary>
    public bool AllowOversized { get; init; }
}

/// <summary>
/// Splits sectors off a room, and off its flip room, into a new room. This is an edit of its own (<see cref="TurnRooms"/>).
/// </summary>
/// <remarks>
/// <para>
/// Sectors from one side of the room to the other, up to an outer wall, are cut off: the old room gets smaller, and a portal joins the two rooms. Any other sectors become walls in the old room. The objects on the sectors go to the new room with
/// their ids, and what a trigger, a portal or a ghost block covers there is covered by a new one in the new room. The old room keeps the rest of it; a trigger also stays there on sectors that became walls.
/// </para>
/// <para>
/// <see cref="LevelEditOutcome.AddedRooms"/> has the new room, and then its flip room when there is one. The camera of the user stays where it is, and the old room stays selected, but an object that went to the new room does not.
/// </para>
/// </remarks>
/// <param name="Room">The room, or its flip room.</param>
/// <param name="Area">The sectors that the new room gets within its outer walls. With the walls around them, within the old room, they have to be at least 3 sectors long and wide.</param>
/// <example>
/// Cuts rooms that are longer than 20 sectors in halves:
/// <code>
/// foreach (LevelRoom room in level.Rooms.Where(room =&gt; room.Length &gt; 20))
///     await edits.ApplyAsync(new LevelEdit("Cut long rooms", [new SplitRoom(room.Id, new SectorArea(1, 1, room.Width - 2, (room.Length / 2) - 1))]));
/// </code>
/// </example>
public sealed record SplitRoom(RoomId Room, SectorArea Area) : LevelChange;
