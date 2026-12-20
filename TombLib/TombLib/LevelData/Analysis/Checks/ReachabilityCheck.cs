#nullable enable

using System.Collections.Generic;
using System.Linq;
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
        HashSet<Room> passable = Reached(start, passableOnly: true);
        HashSet<Room> any = Reached(start, passableOnly: false);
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

    // The base rooms that chains of portals reach from a room. The portals of a flip room are followed too: the editor gives a room and its flip room the same portals, but a level may
    // not hold to that.
    private static HashSet<Room> Reached(Room start, bool passableOnly)
    {
        var reached = new HashSet<Room>(ReferenceEqualityComparer.Instance) { start };
        var queue = new Queue<Room>();
        queue.Enqueue(start);

        while (queue.Count > 0)
        {
            Room room = queue.Dequeue();
            IEnumerable<PortalInstance> portals = room.AlternateRoom is { } flipped ? room.Portals.Concat(flipped.Portals) : room.Portals;

            foreach (PortalInstance portal in portals)
            {
                if (passableOnly && !portal.IsTraversable)
                    continue;

                if (reached.Add(portal.AdjoiningRoom))
                    queue.Enqueue(portal.AdjoiningRoom);
            }
        }

        return reached;
    }
}
