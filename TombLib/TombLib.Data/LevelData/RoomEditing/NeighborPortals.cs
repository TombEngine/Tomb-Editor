#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;

namespace TombLib.LevelData.RoomEditing;

/// <summary>Keeps the portals of the rooms around an edited room in step with it.</summary>
public static class NeighborPortals
{
    /// <summary>
    /// Fixes the portals in the neighbors of edited rooms to match those of the rooms, for example after a resize. The portals keep their properties, such as the opacity.
    /// </summary>
    /// <param name="level">The level of the rooms.</param>
    /// <param name="newRooms_">The edited rooms. A flip room stands for its base room.</param>
    /// <param name="oldRooms_">The rooms whose portals in the neighbors are replaced.</param>
    /// <param name="relevantRooms">The neighbors that had portals to the old rooms. The rooms whose geometry can be another one now are added.</param>
    /// <param name="replaced">Hears of each portal of a neighbor that another one takes the place of, first the old one.</param>
    public static void Fixup(Level level, IEnumerable<Room> newRooms_, IEnumerable<Room> oldRooms_, ref HashSet<Room> relevantRooms,
        Action<SectorBasedObjectInstance, SectorBasedObjectInstance>? replaced = null)
    {
        // Required base room
        List<Room> newRooms = newRooms_.Select(room => room.AlternateBaseRoom ?? room).ToList();
        List<Room> oldRooms = oldRooms_.Select(room => room.AlternateBaseRoom ?? room).ToList();

        // Add other certainly relevant rooms
        foreach (Room room in newRooms)
            relevantRooms.Add(room);
        foreach (var relevantRoom in relevantRooms.ToArray())
            if (relevantRoom.AlternateOpposite != null)
                relevantRooms.Add(relevantRoom.AlternateOpposite);

        // Remove old portals from those rooms
        var oldPortals = new List<KeyValuePair<Room, PortalInstance>>();
        foreach (Room relevantRoom in relevantRooms)
            if (!newRooms.Contains(relevantRoom) && !newRooms.Contains(relevantRoom.AlternateOpposite))
                foreach (PortalInstance portal in relevantRoom.Portals.ToList())
                    if (oldRooms.Contains(portal.AdjoiningRoom))
                    {
                        relevantRoom.RemoveObjectAndSingularPortalAndKeepAlive(level, portal);
                        oldPortals.Add(new KeyValuePair<Room, PortalInstance>(relevantRoom, portal));
                    }

        // A helper function
        Func<Room, Room, PortalInstance, (PortalInstance? Old, PortalInstance Portal)> findBestMatch = (room, roomForWhichToFindMatch, portal) =>
        {
            RectangleInt2 oppositeArea = PortalInstance.GetOppositePortalArea(portal.Direction, portal.Area) + room.SectorPos;
            PortalDirection oppositeDirection = PortalInstance.GetOppositeDirection(portal.Direction);

            // Find portal that is closest to the needed spot
            int bestMatchArea = 0;
            PortalInstance? bestMatch = null;
            foreach (var oldPortal in oldPortals)
                if (oldPortal.Key == roomForWhichToFindMatch &&
                    oldPortal.Value.Direction == oppositeDirection &&
                    oldPortal.Value.Area.Intersects(oppositeArea - oldPortal.Key.SectorPos))
                {
                    RectangleInt2 area = oldPortal.Value.Area.Intersect(oppositeArea - oldPortal.Key.SectorPos);
                    int newMatchArea = (area.Width + 1) * (area.Height + 1);
                    if (newMatchArea > bestMatchArea)
                    {
                        bestMatchArea = newMatchArea;
                        bestMatch = oldPortal.Value;
                    }
                }
            if (bestMatch != null)
            {
                bestMatch.AdjoiningRoom = room;
                var copy = (PortalInstance)bestMatch.Clone(oppositeArea - portal.AdjoiningRoom.SectorPos);
                replaced?.Invoke(bestMatch, copy);
                return (bestMatch, copy);
            }
            return (null, new PortalInstance(oppositeArea - portal.AdjoiningRoom.SectorPos, PortalInstance.GetOppositeDirection(portal.Direction), room));
        };

        // Only a portal that was added takes the place of the old one.
        void follow(PortalInstance? oldPortal, PortalInstance newPortal)
        {
            if (oldPortal is not null)
                level.ExtensionParts = level.ExtensionParts.Follow(oldPortal, newPortal);
        }

        // Add new portals where necessary
        foreach (Room room in newRooms)
            foreach (PortalInstance portal in room.Portals)
                if (!newRooms.Contains(portal.AdjoiningRoom))
                {
                    var (oldPortal, newPortal) = findBestMatch(room, portal.AdjoiningRoom, portal);
                    if (newPortal.IsValid(portal.AdjoiningRoom))
                    {
                        portal.AdjoiningRoom.AddObjectAndSingularPortal(level, newPortal);
                        relevantRooms.Add(portal.AdjoiningRoom);
                        follow(oldPortal, newPortal);
                    }
                    if (portal.AdjoiningRoom.AlternateOpposite != null)
                    {
                        (oldPortal, newPortal) = findBestMatch(room, portal.AdjoiningRoom.AlternateOpposite, portal);
                        if (newPortal.IsValid(portal.AdjoiningRoom.AlternateOpposite))
                        {
                            portal.AdjoiningRoom.AlternateOpposite.AddObjectAndSingularPortal(level, newPortal);
                            relevantRooms.Add(portal.AdjoiningRoom.AlternateOpposite);
                            follow(oldPortal, newPortal);
                        }
                    }
                }

        // Cleanup
        foreach (var oldPortal in oldPortals)
            oldPortal.Value.Delete();
    }

    /// <summary>Finds the portals of a group of rooms that lead to other rooms.</summary>
    /// <param name="rooms">The rooms.</param>
    /// <returns>The portals, each on the side of the group.</returns>
    public static IReadOnlyList<PortalInstance> FindOutside(IReadOnlySet<Room> rooms)
        => [.. rooms.SelectMany(static room => room.Portals).Where(portal => !rooms.Contains(portal.AdjoiningRoom))];

    /// <summary>Removes the portals of a group of rooms that lead to other rooms, with their opposite portals.</summary>
    /// <param name="level">The level of the rooms.</param>
    /// <param name="rooms">The rooms.</param>
    /// <param name="beforeRemovePortals">Tells whether to go on without these portals. It is only asked when there are some.</param>
    /// <returns><see langword="false"/> when <paramref name="beforeRemovePortals"/> declined, and all portals are still there.</returns>
    public static bool RemoveOutside(Level level, IEnumerable<Room> rooms, Func<IReadOnlyList<PortalInstance>, bool> beforeRemovePortals)
    {
        IReadOnlyList<PortalInstance> portalsToRemove = FindOutside(rooms.ToHashSet());

        if (portalsToRemove.Count == 0)
            return true;
        if (!beforeRemovePortals(portalsToRemove))
            return false;

        foreach (PortalInstance instance in portalsToRemove)
            if (instance.Room != null)
                instance.Room.RemoveObject(level, instance);
        return true;
    }
}
