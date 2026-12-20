#nullable enable

using System.Collections.Generic;
using System.Linq;
using TombLib.LevelData.Analysis.Spatial;
using TombLib.Wad;

namespace TombLib.LevelData.Analysis.Checks;

/// <summary>
/// Checks that every room can be reached through portals from the room where Lara starts: rooms that no chain of portals that can be passed joins to her room.
/// </summary>
/// <remarks>
/// <para>
/// The chain goes through every portal that can be passed (all but those with solid faces), floor and ceiling portals included, so it tells whether a room is joined to the rest at all,
/// not whether Lara can walk, climb or jump into it: heights, walls and doors are not read. A flip room shares the portals of its room and is reached with it, so the check names base
/// rooms only. Without a placed Lara the check finds nothing; <see cref="LaraCheck"/> reports that.
/// </para>
/// <para>
/// A room can be cut off on purpose (a room for flyby cameras, a store of objects that triggers move), so a finding is a warning.
/// </para>
/// </remarks>
public sealed class ReachabilityCheck : ILevelCheck
{
    /// <summary>The id of the check.</summary>
    public const string CheckId = "reachability";

    /// <inheritdoc />
    public string Id => CheckId;

    /// <inheritdoc />
    public string Description
        => "Unreachable rooms: rooms that no chain of portals that can be passed joins to the room where Lara starts. It follows portals, not the floor: whether Lara can walk, climb or jump "
            + "there is not checked. Flip rooms go with their rooms. Without a placed Lara it finds nothing.";

    /// <inheritdoc />
    public IEnumerable<LevelFinding> Run(Level level)
    {
        Room? laraRoom = level.ExistingRooms.SelectMany(static room => room.Objects).OfType<MoveableInstance>()
            .FirstOrDefault(static moveable => moveable.WadObjectId == WadMoveableId.Lara)?.Room;

        if (laraRoom is null)
            return [];

        Room start = laraRoom.AlternateBaseRoom ?? laraRoom;
        HashSet<Room> passable = RoomConnections.JoinedTo(start, passableOnly: true);
        HashSet<Room> any = RoomConnections.JoinedTo(start, passableOnly: false);
        string from = " from the room '" + start.Name + "' where Lara starts";

        return [.. level.ExistingRooms.Where(room => room.AlternateBaseRoom is null && !passable.Contains(room)).Select(room => new LevelFinding(
            CheckId,
            LevelFindingSeverity.Warning,
            room,
            null,
            any.Contains(room)
                ? "No chain of portals that can be passed leads to this room" + from + ": the way in is through portals with solid faces only."
                : "No chain of portals leads to this room" + from + ".",
            "Connect the room with a portal, or leave it if it is not meant to be reached (a room for flyby cameras or a store of objects)."))];
    }
}
