#nullable enable

using System.Collections.Generic;
using System.Linq;

namespace TombLib.LevelData.Analysis.Spatial;

/// <summary>One hop of a chain of rooms: from a room to the next through its portals.</summary>
/// <param name="From">The room the hop leaves.</param>
/// <param name="To">The room the hop enters.</param>
/// <param name="Portals">The portals of <paramref name="From"/> that lead to <paramref name="To"/> and that the hop may use.</param>
public sealed record RoomHop(Room From, Room To, IReadOnlyList<PortalInstance> Portals);

/// <summary>How two rooms connect.</summary>
/// <param name="Direct">The portals between the two rooms, those of the first room and then those of the second, whether they can be passed or not.</param>
/// <param name="Route">The shortest chain of rooms from the first to the second through portals that can be passed, or <see langword="null"/> when there is none.</param>
/// <param name="SolidRoute">When there is no route, the shortest chain through any portals, those with solid faces included, or <see langword="null"/>.</param>
public sealed record RoomConnection(IReadOnlyList<PortalInstance> Direct, IReadOnlyList<RoomHop>? Route, IReadOnlyList<RoomHop>? SolidRoute);

/// <summary>
/// Finds how two rooms of a level connect through their portals: directly, and through a chain of other rooms. The chain counts rooms, not distance, and
/// takes the portals as the level holds them, flip rooms included as they are linked.
/// </summary>
public static class RoomConnections
{
    /// <summary>Finds how two rooms connect.</summary>
    /// <param name="from">The first room.</param>
    /// <param name="to">The second room, not the first.</param>
    /// <returns>The connection.</returns>
    public static RoomConnection Find(Room from, Room to)
    {
        PortalInstance[] direct = [.. PortalsBetween(from, to, traversableOnly: false), .. PortalsBetween(to, from, traversableOnly: false)];
        IReadOnlyList<RoomHop>? route = Chain(from, to, traversableOnly: true);

        return new RoomConnection(direct, route, route is null ? Chain(from, to, traversableOnly: false) : null);
    }

    /// <summary>
    /// Gets the rooms that chains of portals join to a room. The portals of a flip room are followed too: the editor gives a room and its flip room the same portals, but a level may
    /// not hold to that. Portals always lead to base rooms, so the answer holds base rooms and the start.
    /// </summary>
    /// <param name="start">The room to start from, a base room.</param>
    /// <param name="passableOnly">Whether only portals that can be passed (all but those with solid faces) are followed.</param>
    /// <returns>The rooms, the start included.</returns>
    public static HashSet<Room> JoinedTo(Room start, bool passableOnly)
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

    private static IEnumerable<PortalInstance> PortalsBetween(Room from, Room to, bool traversableOnly)
        => from.Portals.Where(portal => portal.AdjoiningRoom == to && (!traversableOnly || portal.IsTraversable)).OrderBy(static portal => portal.Area.Y0).ThenBy(static portal => portal.Area.X0);

    private static List<RoomHop>? Chain(Room from, Room to, bool traversableOnly)
    {
        var cameFrom = new Dictionary<Room, Room>(ReferenceEqualityComparer.Instance) { [from] = from };
        var queue = new Queue<Room>();
        queue.Enqueue(from);

        while (queue.Count > 0)
        {
            Room room = queue.Dequeue();

            if (room == to)
                return Hops(cameFrom, from, to, traversableOnly);

            foreach (PortalInstance portal in room.Portals)
            {
                if (portal.AdjoiningRoom is not { } next || traversableOnly && !portal.IsTraversable || cameFrom.ContainsKey(next))
                    continue;

                cameFrom[next] = room;
                queue.Enqueue(next);
            }
        }

        return null;
    }

    private static List<RoomHop> Hops(Dictionary<Room, Room> cameFrom, Room from, Room to, bool traversableOnly)
    {
        var hops = new List<RoomHop>();

        for (Room room = to; room != from; room = cameFrom[room])
        {
            Room previous = cameFrom[room];
            hops.Add(new RoomHop(previous, room, [.. PortalsBetween(previous, room, traversableOnly)]));
        }

        hops.Reverse();
        return hops;
    }
}
